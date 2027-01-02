using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using DWSIM.Automation.FluentAPI;
using DWSIM.ConsequenceStudies.Core;
using DWSIM.ConsequenceStudies.Link;
using DWSIM.Extensions.SolidCraft.ConsequenceStudies;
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
