using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using DWSIM.Automation.FluentAPI;
using DWSIM.Extensions.SolidCraft.Viewer3D;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SkiaSharp;

namespace DWSIM.FluentAPI.Tests
{
    /// <summary>
    /// The monitors of the control room in the DWSIM 3D window: the frames the screen host sends for
    /// the flowsheet and the trends of an area, and what the mouse does on them.
    /// </summary>
    [TestFixture]
    public class ControlRoomScreensTests
    {
        sealed class Sink
        {
            public readonly List<JObject> Frames = new List<JObject>();
            public void Add(JObject m) { lock (Frames) Frames.Add(m); }
            public List<JObject> Of(string id) { lock (Frames) return Frames.Where(f => (string)f["id"] == id).ToList(); }
            public JObject Wait(string id, int after, int ms = 8000)
            {
                var until = DateTime.UtcNow.AddMilliseconds(ms);
                while (DateTime.UtcNow < until)
                {
                    var l = Of(id);
                    if (l.Count > after) return l[after];
                    Thread.Sleep(20);
                }
                return null;
            }
        }

        static Flowsheet Plant()
        {
            var fs = Flowsheet.Create("screens").WithCompound("Water").WithPropertyPackage(PropertyPackages.SteamTables);
            var feed = fs.AddMaterialStream("1").At(300.Kelvin(), 101325.0.Pascal()).WithMassFlow(10.KgPerSecond());
            var s2 = fs.AddMaterialStream("2");
            var s3 = fs.AddMaterialStream("3");
            fs.AddPump("P-1").ConnectFeed(feed, 0).ConnectProduct(s2, 0);
            fs.AddHeater("E-1").ConnectFeed(s2, 0).ConnectProduct(s3, 0);
            fs.AutoLayout();
            fs.Solve();
            return fs;
        }

        static JArray Subscribe(params object[][] screens) => new JArray(screens.Select(s => new JObject { ["id"] = (string)s[0], ["src"] = (string)s[1], ["w"] = (int)s[2], ["h"] = (int)s[3], ["fps"] = 5 }));

        [Test]
        public void AScreenSendsAWholeFrameThenOnlyWhatChanges()
        {
            var fs = Plant();
            var sink = new Sink();
            using (var host = new ScreenHost(fs.Inner, sink.Add, a => a(), new TrendStore()))
            {
                host.Subscribe(Subscribe(new object[] { "a", "area:0", 640, 360 }, new object[] { "t", "trend:0", 480, 270 }));
                var first = sink.Wait("a", 0);
                Assert.That(first, Is.Not.Null, "the area screen sends a frame");
                Assert.That((int)first["w"], Is.EqualTo(640));
                using (var bmp = SKBitmap.Decode(Convert.FromBase64String((string)first["full"])))
                {
                    Assert.That(bmp.Width, Is.EqualTo(640));
                    Assert.That(bmp.Height, Is.EqualTo(360));
                    var colours = new HashSet<SKColor>();
                    for (var x = 0; x < 640; x += 8) for (var y = 0; y < 360; y += 8) colours.Add(bmp.GetPixel(x, y));
                    Assert.That(colours.Count, Is.GreaterThan(5), "the flowsheet is drawn on it");
                }
                Assert.That(sink.Wait("t", 0), Is.Not.Null, "the trend screen sends a frame");
                Thread.Sleep(800);
                Assert.That(sink.Of("a").Count, Is.EqualTo(1), "a screen that did not change sends nothing more");

                // the wheel zooms in about the middle: the screen sends what changed
                var zoom = ((FlowsheetScreen)host.SourceOf("a")).Zoom;
                host.Input(new JObject { ["id"] = "a", ["kind"] = "wheel", ["x"] = 320, ["y"] = 180, ["delta"] = 1 });
                var second = sink.Wait("a", 1);
                Assert.That(second, Is.Not.Null);
                Assert.That(((FlowsheetScreen)host.SourceOf("a")).Zoom, Is.GreaterThan(zoom * 1.1f));
                Assert.That(second["full"] != null || second["tiles"] != null, Is.True);
                Assert.That((long)second["seq"], Is.EqualTo(2));

                host.Subscribe(new JArray());
                Assert.That(host.Count, Is.EqualTo(0), "the window stopped looking");
            }
        }

        [Test]
        public void AClickSelectsTheObjectAndADoubleClickOpensItsEditor()
        {
            var fs = Plant();
            var sink = new Sink();
            string clicked = null, edited = null;
            using (var host = new ScreenHost(fs.Inner, sink.Add, a => a(), new TrendStore()))
            {
                host.Selected = id => clicked = id;
                host.Edit = id => { edited = id; return true; };
                host.Subscribe(Subscribe(new object[] { "f", "flowsheet", 800, 450 }));
                Assert.That(sink.Wait("f", 0), Is.Not.Null);
                var heater = fs.Inner.GetFlowsheetSimulationObject("E-1").GraphicObject;
                var at = ((FlowsheetScreen)host.SourceOf("f")).ToScreen(heater.X + heater.Width / 2f, heater.Y + heater.Height / 2f);
                Assert.That(at.X > 0 && at.X < 800 && at.Y > 0 && at.Y < 450, Is.True, "the heater is on the screen");
                host.Input(new JObject { ["id"] = "f", ["kind"] = "down", ["x"] = at.X, ["y"] = at.Y, ["button"] = 1 });
                host.Input(new JObject { ["id"] = "f", ["kind"] = "up", ["x"] = at.X, ["y"] = at.Y, ["button"] = 1 });
                Assert.That(clicked, Is.EqualTo(heater.Name));
                host.Input(new JObject { ["id"] = "f", ["kind"] = "dblclick", ["x"] = at.X, ["y"] = at.Y, ["button"] = 1 });
                Assert.That(edited, Is.EqualTo(heater.Name));
                // a drag pans: the heater moves on the screen by the drag
                host.Input(new JObject { ["id"] = "f", ["kind"] = "down", ["x"] = 100, ["y"] = 100, ["button"] = 1 });
                host.Input(new JObject { ["id"] = "f", ["kind"] = "move", ["x"] = 160, ["y"] = 130, ["button"] = 1 });
                host.Input(new JObject { ["id"] = "f", ["kind"] = "up", ["x"] = 160, ["y"] = 130, ["button"] = 1 });
                var moved = ((FlowsheetScreen)host.SourceOf("f")).ToScreen(heater.X + heater.Width / 2f, heater.Y + heater.Height / 2f);
                Assert.That(moved.X - at.X, Is.EqualTo(60).Within(0.5));
                Assert.That(moved.Y - at.Y, Is.EqualTo(30).Within(0.5));
            }
        }

        [Test]
        public void TheLinkHandsTheScreensToItsHost()
        {
            var fs = Plant();
            var link = new FlowsheetLink(fs.Inner);
            link.Handle(new JObject { ["type"] = SceneProtocol.ScreenSubscribe, ["screens"] = Subscribe(new object[] { "x", "area:1", 320, 180 }) });
            Assert.That(link.Monitors, Is.Not.Null);
            Assert.That(link.Monitors.Count, Is.EqualTo(1));
            link.Stop();
        }
    }
}
