using System;
using System.Linq;
using DWSIM.Automation.FluentAPI;
using DWSIM.Extensions.AI.Assistant;
using DWSIM.Thermodynamics.Exergy;
using DWSIM.Thermodynamics.Streams;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace DWSIM.FluentAPI.Tests
{
    /// <summary>
    /// The assistant's exergy routes (<c>/api/ext/exergy/...</c>), called the way the assistant extension calls them, on
    /// a pump, a heater and a valve of water.
    /// </summary>
    [TestFixture]
    public class ExergyRoutesTests
    {
        static Flowsheet PumpHeaterValve()
        {
            var fs = Flowsheet.Create("Exergy routes").WithCompound("Water").WithPropertyPackage(PropertyPackages.SteamTables);
            var feed = fs.AddMaterialStream("feed").At(300.Kelvin(), 101325.0.Pascal()).WithMassFlow(10.KgPerSecond());
            var s2 = fs.AddMaterialStream("2");
            var s3 = fs.AddMaterialStream("3");
            var outlet = fs.AddMaterialStream("out");
            var w = fs.AddEnergyStream("W-1");
            var q = fs.AddEnergyStream("Q-1");
            fs.AddPump("P-1").ConnectFeed(feed, 0).ConnectProduct(s2, 0).ConnectEnergyFeed(w, 1).WithOutletPressure(10.Bar());
            fs.AddHeater("E-1").ConnectFeed(s2, 0).ConnectProduct(s3, 0).ConnectEnergyFeed(q, 1).WithOutletTemperature(350.0.Kelvin());
            fs.AddValve("V-1").ConnectFeed(s3, 0).ConnectProduct(outlet, 0).WithOutletPressure(2.Bar());
            fs.AutoLayout();
            fs.Solve();
            return fs;
        }

        static JObject Call(Flowsheet fs, string route, object body = null)
        {
            var text = body == null ? "" : JObject.FromObject(body).ToString();
            return JObject.Parse(ExergyRoutes.Handle(fs.Inner, "POST", route, text, () => { }));
        }

        static bool Ok(JObject a) => (bool?)a["success"] == true;

        static MaterialStream Stream(Flowsheet fs, string tag) =>
            (MaterialStream)fs.Inner.SimulationObjects.Values.First(o => o.GraphicObject.Tag == tag);

        [Test]
        public void TheAssistantExtensionAnswersTheExergyPrefix()
        {
            Assert.That(ExergyRoutes.RoutePrefix, Is.EqualTo("exergy"));
            Assert.That(ExtensionRoutes.Installed(), Does.Contain("exergy"));
        }

        [Test]
        public void TheSettingsAreReadCheckedAndKeptInTheFlowsheet()
        {
            var fs = PumpHeaterValve();
            var a = Call(fs, "settings");
            Assert.That(Ok(a), Is.True, a.ToString());
            Assert.That((double)a["environment"]["temperature_k"], Is.EqualTo(298.15).Within(1e-9));
            Assert.That((string)a["environment"]["element_table"], Is.EqualTo("rivero_garfias_2006"));
            Assert.That(a["units"].Select(u => (string)u["unit"]), Is.EquivalentTo(new[] { "E-1", "P-1", "V-1" }));
            Assert.That(a["outlets"].Any(o => (string)o["stream"] == "out" && !(bool)o["waste"]), Is.True, a.ToString());
            var heaterEnergy = a["energy_streams"].Select(e => (string)e["stream"]).ToList();

            // a wrong tag leaves everything as it was
            var bad = Call(fs, "settings", new { temperature_c = 20.0, zone = new[] { "NOPE" } });
            Assert.That(Ok(bad), Is.False);
            Assert.That((string)bad["message"], Does.Contain("NOPE"));
            Assert.That(ExergyStudy.Load(fs.Inner), Is.Null, "a refused change must not write the study");

            Assert.That(heaterEnergy, Is.EquivalentTo(new[] { "Q-1", "W-1" }));
            var heat = "Q-1";

            var b = Call(fs, "settings", new
            {
                temperature_c = 20.0,
                pressure_kpa = 100.0,
                element_table = "kotas_1995",
                waste_streams = new[] { "out" },
                energy_streams = new[] { new { stream = heat, carries = "heat", temperature_k = 450.0 } },
                desired_effects = new[] { new { unit = "V-1", rule = "none" } }
            });
            Assert.That(Ok(b), Is.True, b.ToString());
            Assert.That((bool)b["changed"], Is.True);
            var study = ExergyStudy.Load(fs.Inner);
            Assert.That(study, Is.Not.Null);
            Assert.That(study.Environment.Temperature, Is.EqualTo(293.15).Within(1e-9));
            Assert.That(study.Environment.Pressure, Is.EqualTo(100000.0).Within(1e-9));
            Assert.That(study.Environment.ElementTable, Is.EqualTo(ElementExergyTableSource.Kotas1995));
            var outName = Stream(fs, "out").Name;
            Assert.That(study.StreamRoles[outName], Is.EqualTo(StreamRole.Waste));
            Assert.That(study.HeatTemperatures.Values.Single(), Is.EqualTo(450.0).Within(1e-9));
            Assert.That(study.DesiredEffects.Values.Single(), Is.EqualTo(DesiredEffectRule.None));
            Assert.That(b["units"].First(u => (string)u["unit"] == "V-1")["desired_effect"].ToString(), Is.EqualTo("none"));
        }

        [Test]
        public void TheBalanceStreamsHintsAndChartComeFromTheCalculation()
        {
            var fs = PumpHeaterValve();
            Assert.That(Ok(Call(fs, "settings", new { waste_streams = new[] { "out" } })), Is.True);

            var run = Call(fs, "run");
            Assert.That(Ok(run), Is.True, run.ToString());
            var direct = ExergyBalanceCalculator.Calculate(fs.Inner, ExergyStudy.Load(fs.Inner));
            Assert.That((int)run["unit_count"], Is.EqualTo(3));
            foreach (var b in direct.Units)
            {
                var row = run["units"].First(u => (string)u["unit"] == b.Tag);
                Assert.That((double)row["input_kw"], Is.EqualTo(b.InputRate).Within(1e-5 * Math.Max(1.0, Math.Abs(b.InputRate))), b.Tag);
                Assert.That((double)row["irreversibility_kw"], Is.EqualTo(b.Irreversibility).Within(1e-5 * Math.Max(1.0, Math.Abs(b.InputRate))), b.Tag);
            }

            // an adiabatic valve destroys I = T0 m (s_out - s_in) (Gouy-Stodola, eq. 3.15 of Kotas, 1995 reprint)
            var s3 = Stream(fs, "3");
            var so = Stream(fs, "out");
            var gouyStodola = 298.15 * s3.GetMassFlow() * (so.GetMassEntropy() - s3.GetMassEntropy());
            var valve = run["units"].First(u => (string)u["unit"] == "V-1");
            Assert.That(gouyStodola, Is.GreaterThan(0.0));
            Assert.That((double)valve["irreversibility_kw"], Is.EqualTo(gouyStodola).Within(0.01 * gouyStodola));

            // the waste outlet carries the external loss of the zone
            var streams = Call(fs, "streams", new { streams = new[] { "out" } });
            Assert.That(Ok(streams), Is.True, streams.ToString());
            var outRow = streams["material_streams"].Single();
            Assert.That((double)run["zone"]["external_loss_kw"], Is.EqualTo((double)outRow["total_kw"]).Within(1e-4 * Math.Max(1.0, Math.Abs((double)outRow["total_kw"]))));

            // the heater's heat takes the mean temperature of the stream it heats
            var all = Call(fs, "streams");
            var heat = all["energy_streams"].First(e => (string)e["stream"] == "Q-1");
            Assert.That((string)heat["carries"], Is.EqualTo("heat"));
            Assert.That((string)all["energy_streams"].First(e => (string)e["stream"] == "W-1")["carries"], Is.EqualTo("work"));
            var tMean = (double)heat["temperature_k"];
            Assert.That(tMean, Is.InRange(300.0, 350.0));
            Assert.That((double)heat["exergy_kw"], Is.EqualTo((double)heat["energy_kw"] * (1.0 - 298.15 / tMean)).Within(1e-3 * Math.Abs((double)heat["energy_kw"])));

            var hints = Call(fs, "hints", new { unit = "V-1" });
            Assert.That(Ok(hints), Is.True, hints.ToString());
            Assert.That((bool)hints["units"][0]["covered"], Is.True);
            Assert.That(hints["units"][0]["hints"].Count(), Is.EqualTo(1));
            Assert.That((string)hints["source"], Does.Contain("Ghannadzadeh"));
            Assert.That(Ok(Call(fs, "hints", new { unit = "NOPE" })), Is.False);

            var chart = Call(fs, "chart");
            Assert.That(Ok(chart), Is.True, chart.ToString());
            var png = Convert.FromBase64String((string)chart["_images"][0]["png_base64"]);
            Assert.That(png.Take(4), Is.EqualTo(new byte[] { 0x89, 0x50, 0x4E, 0x47 }));
            Assert.That(chart["rows"].Count(), Is.EqualTo(3));
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(TestContext.CurrentContext.WorkDirectory, "exergy_losses_chart.png"), png);
        }
    }
}
