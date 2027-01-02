using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using DWSIM.Automation.FluentAPI;
using DWSIM.ConsequenceStudies.Link;
using DWSIM.Extensions.SolidCraft.ConsequenceStudies;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace DWSIM.ConsequenceStudies.Tests
{
    /// <summary>
    /// The fields of a study next to the simulation file: DWSIM copies them into plant.consequence when it writes
    /// plant.dwxmz, the study points at them with relative paths, a copy saved under another name takes them along,
    /// and a study whose folder is gone says which runs lost their results.
    /// </summary>
    [TestFixture, NonParallelizable]
    public class FieldsFolderTests
    {
        string root = "", plantDir = "";

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "cs-fields-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(root);
            ConsequenceFields.Hook();
        }

        [TearDown]
        public void TearDown()
        {
            try { Directory.Delete(root, true); } catch { }
            try { if (plantDir.Length > 0) Directory.Delete(plantDir, true); } catch { }
        }

        /// <summary>A flowsheet with a study whose runs wrote cases in a work folder, and a model beside it.</summary>
        Flowsheet PlantWithStudy(out string work)
        {
            work = Path.Combine(root, "work");
            // a flat case of snapshots (NativeRans and the other extender solvers)
            var flat = Directory.CreateDirectory(Path.Combine(work, "sim1")).FullName;
            File.WriteAllBytes(Path.Combine(flat, "0.bin"), new byte[1000]);
            File.WriteAllBytes(Path.Combine(flat, "10.bin"), new byte[2000]);
            File.WriteAllText(Path.Combine(flat, "solver.log"), "not kept");
            // an OpenFOAM wind field case
            var foam = Path.Combine(work, "wind1");
            Directory.CreateDirectory(Path.Combine(foam, "system"));
            File.WriteAllText(Path.Combine(foam, "system", "controlDict"), "ctrl");
            Directory.CreateDirectory(Path.Combine(foam, "200"));
            File.WriteAllText(Path.Combine(foam, "200", "U"), "field");
            Directory.CreateDirectory(Path.Combine(foam, "processor0"));
            File.WriteAllText(Path.Combine(foam, "processor0", "junk"), "not kept");
            // a model with its material and texture
            var models = Directory.CreateDirectory(Path.Combine(root, "models")).FullName;
            File.WriteAllText(Path.Combine(models, "tank.obj"), "mtllib tank.mtl\nv 0 0 0\n");
            File.WriteAllText(Path.Combine(models, "tank.mtl"), "newmtl a\nmap_Kd tex/steel.png\n");
            Directory.CreateDirectory(Path.Combine(models, "tex"));
            File.WriteAllBytes(Path.Combine(models, "tex", "steel.png"), new byte[10]);
            // the plant DWSIM 3D exported for the study stays out of the folder
            plantDir = Directory.CreateDirectory(Path.Combine(ConsequenceLink.PlantExportRoot, "test" + Guid.NewGuid().ToString("N").Substring(0, 6))).FullName;
            File.WriteAllText(Path.Combine(plantDir, "plant.obj"), "v 0 0 0\n");

            var study = new XElement("Scene3D", new XAttribute("Name", "study"),
                new XElement("Decorations",
                    new XElement("Decoration", new XAttribute("Id", "d1"), new XAttribute("Name", "Tank"), new XAttribute("FilePath", Path.Combine(models, "tank.obj")), new XAttribute("TexturePath", "")),
                    new XElement("Decoration", new XAttribute("Id", "d2"), new XAttribute("Name", "DWSIM plant"), new XAttribute("FilePath", Path.Combine(plantDir, "plant.obj"))),
                    new XElement("Decoration", new XAttribute("Id", "d3"), new XAttribute("Name", "Box"), new XAttribute("FilePath", "primitive:cube"))),
                new XElement("WindFieldScenarios",
                    new XElement("WindFieldScenario", new XAttribute("Id", "w1"), new XAttribute("Name", "Wind"), new XAttribute("CasePath", foam), new XAttribute("EmbedMode", "ResultsOnly"))),
                new XElement("Simulations",
                    new XElement("Simulation", new XAttribute("Id", "s1"), new XAttribute("Name", "Leak"), new XAttribute("CasePath", flat), new XAttribute("EmbedMode", "ResultsOnly"))));

            var fs = Flowsheet.Create("fields plant").WithCompound("Methane").WithPropertyPackage(PropertyPackages.PengRobinson1978);
            fs.AddMaterialStream("GAS").At(300.0.Kelvin(), 10e5.Pascal()).WithMassFlow(1.0.KgPerSecond()).WithComposition(c => c.Mole("Methane", 1.0));
            ((IDictionary<string, object>)fs.Inner.ExtraProperties)[ConsequenceLink.StorageKey] = study.ToString();
            return fs;
        }

        static XDocument Stored(Flowsheet fs) => XDocument.Parse(ConsequenceLink.StoredProject(fs.Inner));

        static string Attr(XDocument d, string element, string id, string name) =>
            (string)d.Descendants(element).First(e => (string)e.Attribute("Id") == id).Attribute(name);

        [Test]
        public void SavingTheSimulationKeepsTheFieldsNextToIt()
        {
            var fs = PlantWithStudy(out _);
            var file = Path.Combine(root, "plant.dwxmz");
            fs.Save(file);

            var folder = Path.Combine(root, "plant.consequence");
            Assert.That(File.Exists(Path.Combine(folder, "simulations", "s1", "10.bin")), Is.True);
            Assert.That(File.Exists(Path.Combine(folder, "simulations", "s1", "solver.log")), Is.False, "a flat case keeps its snapshots");
            Assert.That(File.Exists(Path.Combine(folder, "windfields", "w1", "200", "U")), Is.True);
            Assert.That(Directory.Exists(Path.Combine(folder, "windfields", "w1", "processor0")), Is.False, "results only");
            Assert.That(File.Exists(Path.Combine(folder, "geometry", "d1", "tex", "steel.png")), Is.True, "the model takes its material and texture");
            Assert.That(Directory.Exists(Path.Combine(folder, "geometry", "d2")), Is.False, "the plant of DWSIM 3D is exported again");

            var d = Stored(fs);
            Assert.That(Attr(d, "Simulation", "s1", "CasePath"), Is.EqualTo("fields://simulations/s1"));
            Assert.That(Attr(d, "WindFieldScenario", "w1", "CasePath"), Is.EqualTo("fields://windfields/w1"));
            Assert.That(Attr(d, "Decoration", "d1", "FilePath"), Is.EqualTo("fields://geometry/d1/tank.obj"));
            Assert.That(Attr(d, "Decoration", "d3", "FilePath"), Is.EqualTo("primitive:cube"));

            var manifest = JObject.Parse((string)((IDictionary<string, object>)fs.Inner.ExtraProperties)[ConsequenceFields.ManifestKey]);
            Assert.That(manifest["entries"].Select(e => (string)e["path"]), Is.EquivalentTo(new[] { "simulations/s1", "windfields/w1", "geometry/d1" }));
            Assert.That((long)manifest["entries"].First(e => (string)e["id"] == "s1")["bytes"], Is.EqualTo(3000));

            // the file opens with the study pointing at the folder
            var again = Flowsheet.Load(file);
            var xml = ConsequenceFields.Resolve(again.Inner, out var missing, out var resolvedFolder);
            Assert.That(missing, Is.Empty);
            Assert.That(resolvedFolder, Is.EqualTo(folder));
            Assert.That(Attr(XDocument.Parse(xml), "Simulation", "s1", "CasePath"), Is.EqualTo(Path.Combine(folder, "simulations", "s1")));
        }

        [Test]
        public void ACopyUnderAnotherNameTakesTheFieldsAlong()
        {
            var fs = PlantWithStudy(out var work);
            fs.Save(Path.Combine(root, "plant.dwxmz"));
            Directory.Delete(work, true); // the work folder is gone; the fields live next to the file now

            var copy = Path.Combine(root, "sub", "plant B.dwxmz");
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            fs.Save(copy);
            var folderB = Path.Combine(root, "sub", "plant B.consequence");
            Assert.That(File.Exists(Path.Combine(folderB, "simulations", "s1", "0.bin")), Is.True);
            Assert.That(File.Exists(Path.Combine(folderB, "geometry", "d1", "tank.mtl")), Is.True);
            Assert.That(File.Exists(Path.Combine(root, "plant.consequence", "simulations", "s1", "0.bin")), Is.True, "the original keeps its folder");
        }

        [Test]
        public void ARunThatLeavesTheStudyLeavesTheFolder()
        {
            var fs = PlantWithStudy(out _);
            var file = Path.Combine(root, "plant.dwxmz");
            fs.Save(file);
            var d = Stored(fs);
            d.Descendants("Simulation").Remove();
            ((IDictionary<string, object>)fs.Inner.ExtraProperties)[ConsequenceLink.StorageKey] = d.ToString();
            File.WriteAllText(Path.Combine(root, "plant.consequence", "notes.txt"), "the user's");
            fs.Save(file);
            Assert.That(Directory.Exists(Path.Combine(root, "plant.consequence", "simulations")), Is.False);
            Assert.That(File.Exists(Path.Combine(root, "plant.consequence", "notes.txt")), Is.True, "files of the user stay");
        }

        [Test]
        public async Task AStudyWithoutItsFolderSaysWhatToRunAgain()
        {
            var fs = PlantWithStudy(out var work);
            var file = Path.Combine(root, "plant.dwxmz");
            fs.Save(file);
            Directory.Delete(work, true);
            Directory.Delete(Path.Combine(root, "plant.consequence"), true);

            var again = Flowsheet.Load(file);
            using (var link = new ConsequenceLink(again.Inner))
            using (var client = new DwsimLinkClient())
            {
                link.Start();
                await client.ConnectAsync(link.Port, link.Token);
                var study = await client.LoadStudyAsync();
                var missing = (JArray)study["missing"];
                Assert.That(missing.Select(m => (string)m["id"]), Is.EquivalentTo(new[] { "s1", "w1", "d1" }));
                Assert.That((string)study["folder"], Is.EqualTo(Path.Combine(root, "plant.consequence")));
            }
        }

        [Test]
        public async Task TheOpenWindowTakesThePathsOfTheCopies()
        {
            var fs = PlantWithStudy(out var work);
            using (var link = new ConsequenceLink(fs.Inner))
            using (var client = new DwsimLinkClient())
            {
                link.Start();
                await client.ConnectAsync(link.Port, link.Token);
                var got = new BlockingCollection<JObject>();
                client.MessageReceived += m => got.Add(m);
                fs.Save(Path.Combine(root, "plant.dwxmz"));
                Assert.That(got.TryTake(out var msg, 5000), Is.True, "the window hears of the copies");
                Assert.That((string)msg["type"], Is.EqualTo("fields"));
                Assert.That((string)msg["paths"]["simulations/s1"], Is.EqualTo(Path.Combine(root, "plant.consequence", "simulations", "s1")));
                Assert.That((string)msg["paths"]["geometry/d1/FilePath"], Is.EqualTo(Path.Combine(root, "plant.consequence", "geometry", "d1", "tank.obj")));
            }
        }
    }
}
