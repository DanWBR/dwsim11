//    Copyright 2026 Daniel Wagner O. de Medeiros
//
//    This file is part of DWSIM.
//
//    DWSIM is free software: you can redistribute it and/or modify
//    it under the terms of the GNU General Public License as published by
//    the Free Software Foundation, either version 3 of the License, or
//    (at your option) any later version.
//
//    DWSIM is distributed in the hope that it will be useful,
//    but WITHOUT ANY WARRANTY; without even the implied warranty of
//    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
//    GNU General Public License for more details.
//
//    You should have received a copy of the GNU General Public License
//    along with DWSIM.  If not, see <http://www.gnu.org/licenses/>.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DWSIM.Automation.FluentAPI;
using DWSIM.Extensions.SolidCraft;
using DWSIM.Extensions.SolidCraft.Viewer3D;
using DWSIM.Extensions.SolidCraft.Viewer3D.ModelImport;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace DWSIM.FluentAPI.Tests
{
    /// <summary>
    /// Where an imported plant model stands and how it looks: the ground at the level where its
    /// legs end, the lift the user gives it, the paint by kind of a model in one plain material,
    /// and the equipment that DWSIM draws itself in place of the model's. The model is a drum
    /// D-102 lying on four legs, each leg on a concrete block, all in one plain material.
    /// </summary>
    [TestFixture]
    public class ModelGroundTests
    {
        string _dir;
        string _cacheRoot;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "dwsim-model-ground-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _cacheRoot = ModelImporter.CacheRoot;
            ModelImporter.CacheRoot = Path.Combine(_dir, "cache");
        }

        [TearDown]
        public void TearDown()
        {
            ModelImporter.CacheRoot = _cacheRoot;
            TempFolder.Delete(_dir);
        }

        static MeshPart Box(string name, double[] min, double[] max)
        {
            var pos = new List<float>();
            var idx = new List<int>();
            Action<double[][]> face = q =>
            {
                var at = pos.Count / 3;
                foreach (var p in q) pos.AddRange(p.Select(x => (float)x));
                idx.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
            };
            double x0 = min[0], y0 = min[1], z0 = min[2], x1 = max[0], y1 = max[1], z1 = max[2];
            face(new[] { new[] { x0, y0, z0 }, new[] { x0, y1, z0 }, new[] { x1, y1, z0 }, new[] { x1, y0, z0 } });
            face(new[] { new[] { x0, y0, z1 }, new[] { x1, y0, z1 }, new[] { x1, y1, z1 }, new[] { x0, y1, z1 } });
            face(new[] { new[] { x0, y0, z0 }, new[] { x1, y0, z0 }, new[] { x1, y0, z1 }, new[] { x0, y0, z1 } });
            face(new[] { new[] { x0, y1, z0 }, new[] { x0, y1, z1 }, new[] { x1, y1, z1 }, new[] { x1, y1, z0 } });
            face(new[] { new[] { x0, y0, z0 }, new[] { x0, y0, z1 }, new[] { x0, y1, z1 }, new[] { x0, y1, z0 } });
            face(new[] { new[] { x1, y0, z0 }, new[] { x1, y1, z0 }, new[] { x1, y1, z1 }, new[] { x1, y0, z1 } });
            return new MeshPart { Name = name, Material = -1, Positions = pos.ToArray(), Indices = idx.ToArray() };
        }

        /// <summary>A closed horizontal cylinder along X, as one part.</summary>
        static MeshPart Drum(string name, double x0, double x1, double z, double r, int n = 24)
        {
            var pos = new List<float>();
            var idx = new List<int>();
            foreach (var x in new[] { x0, x1 })
                for (var i = 0; i < n; i++)
                {
                    var t = 2 * Math.PI * i / n;
                    pos.AddRange(new[] { (float)x, (float)(r * Math.Cos(t)), (float)(z + r * Math.Sin(t)) });
                }
            pos.AddRange(new[] { (float)x0, 0f, (float)z, (float)x1, 0f, (float)z });
            int ca = 2 * n, cb = 2 * n + 1;
            for (var i = 0; i < n; i++)
            {
                int i0 = i, i1 = (i + 1) % n, j0 = n + i, j1 = n + (i + 1) % n;
                idx.AddRange(new[] { i0, i1, j1, i0, j1, j0, ca, i1, i0, cb, j0, j1 });
            }
            return new MeshPart { Name = name, Material = -1, Positions = pos.ToArray(), Indices = idx.ToArray() };
        }

        /// <summary>
        /// The drum D-102 (3 m across, 6 m long, its axis 4.5 m up), on four legs of 0.2 m that go
        /// from 0.8 m to 3.2 m, each on a block of concrete from the floor to 0.8 m.
        /// </summary>
        static ImportedModel DrumOnLegs(bool platform = false)
        {
            var m = new ImportedModel { Format = "test", Up = UpAxis.Z, Units = ModelUnits.Meters };
            m.Parts.Add(Drum("D-102", 0, 6, 4.5, 1.5));
            // a platform on top of the drum that reaches 4.5 m out to one side, as a sphere's stair does
            if (platform) m.Parts.Add(Box("platform", new[] { 2.0, -6.0, 5.9 }, new[] { 4.0, 0.5, 6.0 }));
            var k = 0;
            foreach (var x in new[] { 1.0, 5.0 })
                foreach (var y in new[] { -0.8, 0.8 })
                {
                    k++;
                    m.Parts.Add(Box("leg " + k, new[] { x - 0.1, y - 0.1, 0.8 }, new[] { x + 0.1, y + 0.1, 3.2 }));
                    m.Parts.Add(Box("block " + k, new[] { x - 0.5, y - 0.5, 0.0 }, new[] { x + 0.5, y + 0.5, 0.8 }));
                }
            return m;
        }

        static JObject Wait(List<JObject> sent, string type, int seconds = 120)
        {
            var until = DateTime.UtcNow.AddSeconds(seconds);
            while (DateTime.UtcNow < until)
            {
                lock (sent)
                {
                    var m = sent.LastOrDefault(x => (string)x["type"] == type && (string)x["state"] != "importing");
                    if (m != null) return m;
                }
                System.Threading.Thread.Sleep(50);
            }
            return null;
        }

        static JObject LastOf(List<JObject> sent, string type)
        {
            lock (sent) return sent.LastOrDefault(x => (string)x["type"] == type);
        }

        /// <summary>The flowsheet with the separator D-102 and the link with the drum imported.</summary>
        FlowsheetLink Imported(out Flowsheet fs, out List<JObject> sent, bool platform = false)
        {
            fs = Flowsheet.Create("plant model ground").WithCompound("Water").WithPropertyPackage(PropertyPackages.SteamTables);
            var feed = fs.AddMaterialStream("1").At(300.Kelvin(), 101325.0.Pascal()).WithMassFlow(1.KgPerSecond());
            var s2 = fs.AddMaterialStream("2");
            var s3 = fs.AddMaterialStream("3");
            fs.AddSeparator("D-102").ConnectFeed(feed, 0).ConnectProduct(s2, 0).ConnectProduct(s3, 1);
            fs.AutoLayout();
            var glb = Path.Combine(_dir, "drum.glb");
            GlbWriter.WriteParts(DrumOnLegs(platform), glb);
            var link = new FlowsheetLink(fs.Inner);
            var got = new List<JObject>();
            link.MessageSent += x => { lock (got) got.Add(x); };
            link.Handle(new JObject { ["type"] = SceneProtocol.ModelImport, ["path"] = glb });
            var status = Wait(got, SceneProtocol.ModelStatus);
            Assert.That(status, Is.Not.Null);
            Assert.That((string)status["state"], Is.EqualTo("done"), (string)status["message"]);
            link.ModelEditsInline = true;
            sent = got;
            return link;
        }

        static JObject Edit(FlowsheetLink link, List<JObject> sent, string type, JObject fields)
        {
            fields["type"] = type;
            var a = link.Handle(fields);
            Assert.That((string)a["type"], Is.EqualTo(SceneProtocol.Ack), type + ": " + a["message"]);
            var err = LastOf(sent, SceneProtocol.Error);
            var last = LastOf(sent, SceneProtocol.ModelGroups);
            Assert.That(last, Is.Not.Null, type);
            Assert.That(err == null || sent.IndexOf(err) < sent.IndexOf(last), Is.True, type + ": " + err?["message"]);
            return last;
        }

        [Test]
        public void TheSupportLevelIsWhereMostLegsEnd()
        {
            Func<double, double, Island> upright = (z0, z1) => new Island { Min = new[] { 0, 0, z0 }, Max = new[] { 0.2, 0.2, z1 } };
            var legs = new List<Island> { upright(2.49, 14), upright(2.5, 14), upright(2.52, 14), upright(2.49, 9) };
            legs.Add(upright(0.0, 3.0));
            legs.Add(new Island { Min = new[] { 0, 0, 0.0 }, Max = new[] { 5, 5, 0.8 } });
            // the handrail of a platform on top: many short posts
            for (var k = 0; k < 10; k++) legs.Add(new Island { Min = new[] { k, 0, 23.0 }, Max = new[] { k + 0.05, 0.05, 24.1 } });
            Assert.That(ModelGeometry.SupportLevel(legs), Is.EqualTo(2.5).Within(1e-9), "four legs end at 2.49 to 2.52 m (the bottom that splits their weight in halves); one post on the floor and the handrail on top weigh less");
            Assert.That(ModelGeometry.SupportLevel(legs.Take(2)), Is.Null, "two pieces aren't enough to tell the ground");
        }

        [Test]
        public void TheLegsTheModelKeepsApartLeaveWithTheEquipmentDwsimDraws()
        {
            var stored = new PlantModelImport { Model = new ModelReference() };
            stored.Groups.Add(new ModelGroup { Id = "g0", Role = "equipment", Object = "SPH-1", DrawnByDwsim = true, Islands = { 0, 1 }, Min = new[] { -10.0, -10, 0 }, Max = new[] { 10.0, 10, 21 } });
            stored.Groups.Add(new ModelGroup { Id = "g1", Role = "equipment", Islands = { 2 }, Min = new[] { 8.0, -1, 0 }, Max = new[] { 9.0, 0, 12 } });
            stored.Groups.Add(new ModelGroup { Id = "g2", Role = "equipment", Islands = { 3 }, Min = new[] { 8.0, -1, 0 }, Max = new[] { 14.0, 0, 3 } });
            stored.Groups.Add(new ModelGroup { Id = "g3", Role = "equipment", Object = "P-1", Islands = { 4 }, Min = new[] { 1.0, 1, 0 }, Max = new[] { 2.0, 2, 1 } });
            Assert.That(ModelImporter.DrawnByDwsim(stored), Is.EqualTo(new[] { 0, 1, 2 }),
                "a leg inside the sphere's box leaves with it; a pipe that goes out of the box and a pump with its own object stay");
            stored.Groups[0].DrawnByDwsim = false;
            Assert.That(ModelImporter.DrawnByDwsim(stored), Is.Empty);
        }

        [Test]
        public void AModelStandsOnItsLegsAndIsPaintedByWhatItIs()
        {
            Flowsheet fs;
            List<JObject> sent;
            var link = Imported(out fs, out sent);
            var stored = ModelStore.Load(fs.Inner);
            Assert.That(stored.Model.Place.Offset[2], Is.EqualTo(-0.8).Within(1e-3), "the legs end at the ground, and the blocks go under it");

            link.Sync();
            var info = (JObject)link.Scene["model"];
            Assert.That((double)info["lift"], Is.EqualTo(0));
            var view = GltfReader.Read((string)info["glb"]);
            double[] min, max;
            view.Bounds(out min, out max);
            Assert.That(min[1], Is.EqualTo(-0.8).Within(1e-3), "in the view (Y up) the blocks reach 0.8 m below the ground");
            var names = view.Materials.Select(x => x.Name).ToList();
            Assert.That(names, Does.Contain("dwsim:vessel"), "the drum is painted as a vessel");
            Assert.That(names, Does.Contain("dwsim:steel"), "the legs as steel");
            Assert.That(names, Does.Contain("dwsim:concrete"), "the blocks on the floor as concrete");
        }

        [Test]
        public void AModelWithMaterialsOfItsOwnKeepsThem()
        {
            var m = DrumOnLegs();
            m.Materials.Add(new ModelMaterial { Name = "blue" });
            m.Materials.Add(new ModelMaterial { Name = "gray" });
            for (var i = 0; i < m.Parts.Count; i++) m.Parts[i].Material = i % 2;
            Assert.That(ModelPaint.IsPlain(m), Is.False);
            Assert.That(ModelPaint.Materials(m, ModelGeometry.Islands(m)), Is.Null);
            Assert.That(ModelPaint.IsPlain(DrumOnLegs()), Is.True);
        }

        [Test]
        public void TheModelIsRaisedLoweredAndPutBackOnItsLegs()
        {
            Flowsheet fs;
            List<JObject> sent;
            var link = Imported(out fs, out sent);
            Edit(link, sent, SceneProtocol.ModelLift, new JObject { ["lift"] = 1.25 });
            Assert.That(ModelStore.Load(fs.Inner).Model.Place.Lift, Is.EqualTo(1.25));
            link.Sync();
            var info = (JObject)link.Scene["model"];
            Assert.That((double)info["lift"], Is.EqualTo(1.25));
            var view = GltfReader.Read((string)info["glb"]);
            double[] min, max;
            view.Bounds(out min, out max);
            Assert.That(min[1], Is.EqualTo(0.45).Within(1e-3), "the whole model went up 1.25 m");

            link.Handle(new JObject { ["type"] = SceneProtocol.Undo });
            Assert.That(ModelStore.Load(fs.Inner).Model.Place.Lift, Is.EqualTo(0), "the window's undo takes the lift back");
            link.Handle(new JObject { ["type"] = SceneProtocol.Redo });
            Assert.That(ModelStore.Load(fs.Inner).Model.Place.Lift, Is.EqualTo(1.25));

            Edit(link, sent, SceneProtocol.ModelLift, new JObject { ["auto"] = true });
            Assert.That(ModelStore.Load(fs.Inner).Model.Place.Lift, Is.EqualTo(0).Within(1e-6), "the legs end at the ground again");

            var bad = link.Handle(new JObject { ["type"] = SceneProtocol.ModelLift, ["lift"] = "high" });
            Assert.That((string)bad["type"], Is.EqualTo(SceneProtocol.Error));
        }

        [Test]
        public void AnEquipmentDrawnByDwsimStandsAtTheMiddleOfItsBody()
        {
            Flowsheet fs;
            List<JObject> sent;
            var link = Imported(out fs, out sent, true);
            var separator = fs.Inner.GetFlowsheetSimulationObject("D-102").Name;
            var payload = Edit(link, sent, SceneProtocol.ModelGroups, new JObject());
            var drum = payload["groups"].OfType<JObject>().First(g => (string)g["suggested"] == separator || (string)g["object"] == separator);
            var gid = (string)drum["id"];
            if ((string)drum["object"] != separator) Edit(link, sent, SceneProtocol.ModelAssign, new JObject { ["group"] = gid, ["accept"] = true });
            var group = ModelStore.Load(fs.Inner).Groups.Single(g => g.Id == gid);
            // the import moves the model to the middle of the plant, so the checks compare the boxes
            Assert.That(group.Max[1] - group.Min[1], Is.EqualTo(7.5).Within(0.01), "the platform is in the drum's group, so its box reaches 4.5 m out to one side");
            Assert.That(group.BodyMin, Is.Not.Null, "the drum is a round body");
            Assert.That(group.BodyMax[1] - group.BodyMin[1], Is.EqualTo(3.0).Within(0.01), "the body's box is the drum alone");
            double bodyX = (group.BodyMin[0] + group.BodyMax[0]) / 2 * 1000, bodyY = (group.BodyMin[1] + group.BodyMax[1]) / 2 * 1000;
            double boxY = (group.Min[1] + group.Max[1]) / 2 * 1000;
            Assert.That(bodyY - boxY, Is.EqualTo(2250).Within(10), "the platform moves the middle of the box 2.25 m off the drum");

            // the model draws the drum: the object stands at the middle of the group's box
            Assert.That(PlantLayout.Load(fs.Inner)[separator].Y, Is.EqualTo(boxY).Within(1));

            // DWSIM draws it: the object stands at the middle of the drum
            Edit(link, sent, SceneProtocol.ModelDraw, new JObject { ["group"] = gid, ["dwsim"] = true });
            var at = PlantLayout.Load(fs.Inner)[separator];
            Assert.That(at.X, Is.EqualTo(bodyX).Within(1));
            Assert.That(at.Y, Is.EqualTo(bodyY).Within(1), "the platform doesn't move the drum DWSIM draws");
            link.Sync();
            var item = link.Scene["items"].OfType<JObject>().Single(i => (string)i["id"] == separator);
            Assert.That((double)item["o"][1], Is.EqualTo(bodyY).Within(1));

            // and back to the model: the middle of the box again
            Edit(link, sent, SceneProtocol.ModelDraw, new JObject { ["group"] = gid, ["dwsim"] = false });
            Assert.That(PlantLayout.Load(fs.Inner)[separator].Y, Is.EqualTo(boxY).Within(1));
        }

        [Test]
        public void AnEquipmentDrawnByDwsimLeavesTheViewOfTheModel()
        {
            Flowsheet fs;
            List<JObject> sent;
            var link = Imported(out fs, out sent);
            var separator = fs.Inner.GetFlowsheetSimulationObject("D-102").Name;
            var payload = Edit(link, sent, SceneProtocol.ModelGroups, new JObject());
            var drum = payload["groups"].OfType<JObject>().First(g => (string)g["suggested"] == separator || (string)g["object"] == separator);
            var gid = (string)drum["id"];
            if ((string)drum["object"] != separator) Edit(link, sent, SceneProtocol.ModelAssign, new JObject { ["group"] = gid, ["accept"] = true });

            link.Sync();
            var plain = (string)link.Scene["model"]["glb"];
            var all = GltfReader.Read(plain).TriangleCount;
            var item = link.Scene["items"].OfType<JObject>().Single(i => (string)i["id"] == separator);
            Assert.That(item["model"], Is.Not.Null, "the model draws the drum");

            payload = Edit(link, sent, SceneProtocol.ModelDraw, new JObject { ["group"] = gid, ["dwsim"] = true });
            Assert.That((bool?)payload["groups"].OfType<JObject>().Single(g => (string)g["id"] == gid)["dwsim"], Is.True);
            var stored = ModelStore.Load(fs.Inner);
            var group = stored.Groups.Single(g => g.Id == gid);
            Assert.That(group.DrawnByDwsim, Is.True);
            link.Sync();
            var view = (string)link.Scene["model"]["glb"];
            Assert.That(Path.GetFileName(view), Does.StartWith("view-"), "a view without the drum");
            Assert.That(File.Exists(view), Is.True);
            Assert.That(GltfReader.Read(view).TriangleCount, Is.LessThan(all), "the drum's triangles left the view");
            item = link.Scene["items"].OfType<JObject>().Single(i => (string)i["id"] == separator);
            Assert.That(item["model"], Is.Null, "DWSIM draws the separator itself");
            Assert.That((int)link.Scene["model"]["drawn"], Is.EqualTo(1));

            // a new match keeps it
            Edit(link, sent, SceneProtocol.ModelGroups, new JObject());
            Assert.That(ModelStore.Load(fs.Inner).Groups.Single(g => g.Id == gid).DrawnByDwsim, Is.True);

            link.Handle(new JObject { ["type"] = SceneProtocol.Undo });
            Assert.That(ModelStore.Load(fs.Inner).Groups.Single(g => g.Id == gid).DrawnByDwsim, Is.False, "the undo gives the drum back to the model");
            link.Sync();
            Assert.That((string)link.Scene["model"]["glb"], Is.EqualTo(plain));

            // a group without an object can't be drawn by DWSIM
            var other = ModelStore.Load(fs.Inner).Groups.FirstOrDefault(g => g.Object == null);
            if (other != null)
            {
                link.Handle(new JObject { ["type"] = SceneProtocol.ModelDraw, ["group"] = other.Id, ["dwsim"] = true });
                Assert.That((string)LastOf(sent, SceneProtocol.Error)["message"], Does.Contain("object"));
            }
        }
    }
}
