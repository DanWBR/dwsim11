using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using DWSIM.Automation.FluentAPI;
using DWSIM.ConsequenceStudies.Core;
using DWSIM.ConsequenceStudies.Link;
using DWSIM.Extensions.SolidCraft.ConsequenceStudies;
using DWSIM.Extensions.SolidCraft.Viewer3D;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace DWSIM.ConsequenceStudies.Tests
{
    /// <summary>
    /// The link between a flowsheet (DWSIM's end, ConsequenceLink) and the Consequence Studies window (DwsimLinkClient):
    /// the hello with the token, the streams and the fluid of one, and the study kept in the flowsheet.
    /// </summary>
    [TestFixture, NonParallelizable]
    public class LinkTests
    {
        static Flowsheet Plant()
        {
            var fs = Flowsheet.Create("link plant").WithCompound("Methane").WithCompound("Propane")
                .WithPropertyPackage(PropertyPackages.PengRobinson1978);
            fs.AddMaterialStream("GAS-1").At(300.0.Kelvin(), 50e5.Pascal()).WithMassFlow(2.0.KgPerSecond())
                .WithComposition(c => c.Mole("Methane", 0.8).Mole("Propane", 0.2));
            fs.Solve();
            return fs;
        }

        [Test]
        public async Task TheWindowGetsTheFluidOfAStreamAndKeepsItsStudyInTheFlowsheet()
        {
            var fs = Plant();
            using (var link = new ConsequenceLink(fs.Inner))
            using (var client = new DwsimLinkClient())
            {
                link.Start();
                var welcome = await client.ConnectAsync(link.Port, link.Token);
                Assert.That((int)welcome["version"], Is.EqualTo(ConsequenceLink.Version));
                Assert.That((string)welcome["flowsheet"], Is.Not.Empty);
                Assert.That((string)welcome["propertypackage"], Does.Contain("<Type>"), "the flowsheet's property package comes with the welcome");

                var streams = await client.StreamsAsync();
                var gas = streams.Single(s => (string)s["tag"] == "GAS-1");
                Assert.That((double)gas["pressure"], Is.EqualTo(50e5).Within(1e-6));

                var fluid = await client.FluidAsync("GAS-1");
                var comps = fluid["compounds"].ToDictionary(c => (string)c["name"], c => (double)c["molefraction"]);
                Assert.That(comps["Methane"], Is.EqualTo(0.8).Within(1e-9));
                Assert.That(comps["Propane"], Is.EqualTo(0.2).Within(1e-9));
                Assert.That((double)fluid["temperature"], Is.EqualTo(300.0).Within(1e-9));

                // the engine flashes the same fluid with the flowsheet's own package
                Assert.That(DwsimThermo.UsePropertyPackage(XElement.Parse((string)fluid["propertypackage"])), Is.Null);
                try
                {
                    var m = DwsimThermo.ComputeMixtureProperties(comps, 300.0, 50e5);
                    var ms = (DWSIM.Thermodynamics.Streams.MaterialStream)fs.Inner.SimulationObjects.Values.First(o => o.GraphicObject.Tag == "GAS-1");
                    Assert.That(m.DensityKgM3, Is.EqualTo(ms.Phases[2].Properties.density.GetValueOrDefault()).Within(1e-6).Percent);
                }
                finally { DwsimThermo.UseNamedPropertyPackage(); }

                Assert.That(await client.LoadProjectAsync(), Is.Null, "a new flowsheet doesn't have a study");
                await client.SaveProjectAsync("<Scene3D><Name>study</Name></Scene3D>");
                Assert.That(ConsequenceLink.StoredProject(fs.Inner), Is.EqualTo("<Scene3D><Name>study</Name></Scene3D>"));
                Assert.That(await client.LoadProjectAsync(), Is.EqualTo("<Scene3D><Name>study</Name></Scene3D>"));
            }
        }

        [Test]
        public async Task ClicksAndDragsInDwsim3DReachTheWindow()
        {
            var fs = Plant();
            using (var link = new ConsequenceLink(fs.Inner))
            using (var client = new DwsimLinkClient())
            {
                link.Start();
                await client.ConnectAsync(link.Port, link.Token);
                var got = new BlockingCollection<JObject>();
                client.MessageReceived += m => got.Add(m);
                var view = new FlowsheetLink(fs.Inner);

                // a click on a surface with the study's point kind (mm in DWSIM 3D, m in the study)
                var answer = view.Handle(new JObject { ["type"] = "hazard.add", ["kind"] = StudyLayers.PointKind, ["at"] = new JArray(12000.0, -3000.0, 4500.0), ["normal"] = new JArray(0.0, 1.0, 0.0) });
                Assert.That(answer == null || answer["error"] == null, Is.True, answer?.ToString());
                Assert.That(got.TryTake(out var placed, 5000), Is.True, "the window gets the point");
                Assert.That((string)placed["type"], Is.EqualTo("placed"));
                Assert.That(placed["at"].Select(v => (double)v), Is.EqualTo(new[] { 12.0, -3.0, 4.5 }));
                Assert.That(placed["normal"].Select(v => (double)v), Is.EqualTo(new[] { 0.0, 1.0, 0.0 }));

                // a detector dragged on the ground
                view.Handle(new JObject { ["type"] = "hazard.move", ["id"] = StudyLayers.DetectorPrefix + "d1", ["at"] = new JArray(2000.0, 7000.0) });
                Assert.That(got.TryTake(out var moved, 5000), Is.True, "the window gets the drag");
                Assert.That((string)moved["type"], Is.EqualTo("moved"));
                Assert.That((string)moved["id"], Is.EqualTo(StudyLayers.DetectorPrefix + "d1"));
                Assert.That((double)moved["at"][0], Is.EqualTo(2.0));

                // the kinds of other tools don't reach the window
                view.Handle(new JObject { ["type"] = "hazard.move", ["id"] = "pha/leak1", ["at"] = new JArray(1.0, 1.0) });
                Assert.That(got.TryTake(out _, 1000), Is.False);
            }
        }

        [Test]
        public void AWindowWithoutTheTokenIsRefused()
        {
            var fs = Plant();
            using (var link = new ConsequenceLink(fs.Inner))
            using (var client = new DwsimLinkClient { Timeout = 5000 })
            {
                link.Start();
                Assert.That(async () => await client.ConnectAsync(link.Port, "wrong"), Throws.Exception);
                Assert.That(link.IsConnected, Is.False);
            }
        }

        [Test]
        public void TheCommandLineGivesThePortAndTheToken()
        {
            var a = DwsimLinkClient.FromArguments(new[] { "--dwsim-port=5123", "--dwsim-token=abc", "--lang=pt-BR" });
            Assert.That(a.HasValue, Is.True);
            Assert.That(a.Value.port, Is.EqualTo(5123));
            Assert.That(a.Value.token, Is.EqualTo("abc"));
            Assert.That(DwsimLinkClient.FromArguments(new[] { "--lang=pt-BR" }).HasValue, Is.False);
        }
    }
}
