using System.Collections.Generic;
using System.Linq;
using DWSIM.Automation.FluentAPI;
using DWSIM.Extensions.SolidCraft.Viewer3D;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace DWSIM.FluentAPI.Tests
{
    /// <summary>
    /// The arrangement of the inside of the control room in the DWSIM 3D window: what a flowsheet
    /// starts with, what the window may change through the link, and how the change reaches the scene.
    /// </summary>
    [TestFixture]
    public class ControlRoomLayoutTests
    {
        static Flowsheet Plant()
        {
            var fs = Flowsheet.Create("control room").WithCompound("Water").WithPropertyPackage(PropertyPackages.SteamTables);
            var feed = fs.AddMaterialStream("1").At(300.Kelvin(), 101325.0.Pascal()).WithMassFlow(10.KgPerSecond());
            var product = fs.AddMaterialStream("2");
            fs.AddPump("P-1").ConnectFeed(feed, 0).ConnectProduct(product, 0);
            fs.AutoLayout();
            fs.Solve();
            return fs;
        }

        static JObject Command(string type, JObject fields)
        {
            fields["type"] = type;
            return fields;
        }

        [Test]
        public void AFlowsheetStartsWithEightPositionsOfFourMonitors()
        {
            var fs = Plant();
            var link = new FlowsheetLink(fs.Inner);
            link.Sync();
            var room = link.Scene["room"] as JObject;
            Assert.That(room, Is.Not.Null, "the scene carries the arrangement");
            var positions = (JArray)room["positions"];
            Assert.That(positions.Count, Is.EqualTo(ControlRoomLayout.DefaultPositions));
            Assert.That(positions.All(p => (int)p["monitors"] == 4 && (string)p["unit"] == ""), Is.True);
            Assert.That(room["cameras"].Select(t => (int)t), Is.EqualTo(new[] { 3, 2 }));
            var props = (IDictionary<string, object>)fs.Inner.ExtraProperties;
            Assert.That(props.ContainsKey(ControlRoomLayout.Key), Is.False, "the default is not written into the file");
        }

        [Test]
        public void AnArrangementFromTheWindowIsKeptAndComesBackInTheScene()
        {
            var fs = Plant();
            var link = new FlowsheetLink(fs.Inner);
            link.Sync();
            var before = link.Scene;
            var sent = new JObject
            {
                ["positions"] = new JArray(
                    new JObject { ["unit"] = "U-100 Separation", ["monitors"] = 3 },
                    new JObject { ["unit"] = "  U-200 Compression  ", ["monitors"] = 2 },
                    new JObject { ["unit"] = "", ["monitors"] = 4 }),
                ["cameras"] = new JArray(2, 1)
            };
            var answer = link.Handle(Command(SceneProtocol.RoomEdit, new JObject { ["room"] = sent }));
            Assert.That((string)answer["type"], Is.Not.EqualTo(SceneProtocol.Error), (string)answer["message"]);

            var kept = ControlRoomLayout.Load(fs.Inner);
            Assert.That(kept.Positions.Select(p => p.Unit), Is.EqualTo(new[] { "U-100 Separation", "U-200 Compression", "" }), "names are trimmed");
            Assert.That(kept.Positions.Select(p => p.Monitors), Is.EqualTo(new[] { 3, 2, 4 }));
            Assert.That(kept.CameraColumns, Is.EqualTo(2));
            Assert.That(kept.CameraRows, Is.EqualTo(1));

            link.Sync();
            Assert.That(link.Scene, Is.Not.SameAs(before), "the change makes a new scene");
            var delta = SceneDiff.Delta(before, link.Scene);
            Assert.That(delta?["room"], Is.Not.Null, "the window gets the arrangement in the delta");
            Assert.That(((JArray)delta["room"]["positions"]).Count, Is.EqualTo(3));
            Assert.That(delta["upsert"], Is.Null, "the equipment did not change");
        }

        [Test]
        public void NumbersOutOfRangeAreBroughtIntoIt()
        {
            var many = new JArray(Enumerable.Range(0, 20).Select(i => new JObject { ["unit"] = new string('x', 60), ["monitors"] = i % 2 == 0 ? 9 : 0 }));
            var layout = ControlRoomLayout.FromJson(new JObject { ["positions"] = many, ["cameras"] = new JArray(7, -2) });
            Assert.That(layout.Positions.Count, Is.EqualTo(ControlRoomLayout.MaxPositions));
            Assert.That(layout.Positions.Select(p => p.Monitors).Distinct().OrderBy(m => m), Is.EqualTo(new[] { 2, 4 }));
            Assert.That(layout.Positions.All(p => p.Unit.Length == 40), Is.True, "a name keeps 40 characters");
            Assert.That(layout.CameraColumns, Is.EqualTo(3));
            Assert.That(layout.CameraRows, Is.EqualTo(1));
        }

        [Test]
        public void AMessageWithoutPositionsIsRefused()
        {
            var fs = Plant();
            var link = new FlowsheetLink(fs.Inner);
            var answer = link.Handle(Command(SceneProtocol.RoomEdit, new JObject { ["room"] = new JObject { ["cameras"] = new JArray(1, 1) } }));
            Assert.That((string)answer["type"], Is.EqualTo(SceneProtocol.Error));
            Assert.That(((IDictionary<string, object>)fs.Inner.ExtraProperties).ContainsKey(ControlRoomLayout.Key), Is.False);
        }

        [Test]
        public void ATextThatDoesNotReadGivesTheDefault()
        {
            var fs = Plant();
            ((IDictionary<string, object>)fs.Inner.ExtraProperties)[ControlRoomLayout.Key] = "{not json";
            var layout = ControlRoomLayout.Load(fs.Inner);
            Assert.That(layout.Positions.Count, Is.EqualTo(ControlRoomLayout.DefaultPositions));
        }
    }
}
