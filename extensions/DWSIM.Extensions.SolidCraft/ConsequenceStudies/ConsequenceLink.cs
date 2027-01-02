//    Copyright 2027 Daniel Wagner O. de Medeiros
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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Xml.Linq;
using DWSIM.Interfaces;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ObjectType = DWSIM.Interfaces.Enums.GraphicObjects.ObjectType;

namespace DWSIM.Extensions.SolidCraft.ConsequenceStudies
{
    /// <summary>
    /// The connection between a flowsheet and the Consequence Studies window: one JSON object per line over a local
    /// socket. DWSIM listens on 127.0.0.1 at a free port and passes the port and a token on the window's command line;
    /// the window says hello with the token, then asks, and DWSIM answers each request with a reply that carries the
    /// same id. DWSIM keeps the study in the flowsheet, so the window never writes the simulation file.
    /// </summary>
    /// <remarks>
    /// Requests (type, then the fields): hello (token, version); plant; streams; fluid (id); load; save (project);
    /// plantmodel (the plant as an OBJ file in metres, z up, in the plant's frame); layers (a hazard message of DWSIM 3D
    /// with the study's objects and results, mm in the plant's frame); show3d (opens the DWSIM 3D window).
    /// Replies: {"type":"reply","id":..,"ok":true,"data":{..}} or {"type":"reply","id":..,"ok":false,"error":".."}.
    /// DWSIM also sends events: bye (the flowsheet closes), raise, and, from DWSIM 3D, placed {kind, at, normal} and
    /// moved {id, at, normal} for the items of the layers whose kind or id starts with <see cref="Prefix"/> (m in the
    /// plant's frame; the normal is null for a place on the ground).
    /// </remarks>
    public sealed class ConsequenceLink : IDisposable
    {
        /// <summary>The version of the protocol.</summary>
        public const int Version = 1;

        /// <summary>The prefix of the kinds and ids of the items the window draws in DWSIM 3D.</summary>
        public const string Prefix = "cs:";

        /// <summary>The key of the study in the flowsheet's extra properties (the project XML, as a string).</summary>
        public const string StorageKey = "ConsequenceStudies.Project";

        /// <summary>Where DWSIM 3D exports the plant for the study (a folder per export).</summary>
        public static readonly string PlantExportRoot = Path.Combine(Path.GetTempPath(), "dwsim-consequence");

        readonly IFlowsheet fs;
        readonly object sendLock = new object();
        TcpListener listener;
        Thread acceptThread;
        TcpClient client;
        StreamWriter writer;
        volatile bool running;

        public ConsequenceLink(IFlowsheet flowsheet)
        {
            fs = flowsheet ?? throw new ArgumentNullException(nameof(flowsheet));
            var bytes = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            Token = BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }

        public IFlowsheet Flowsheet => fs;

        /// <summary>The port the link listens on (0 before <see cref="Start"/>).</summary>
        public int Port { get; private set; }

        /// <summary>The token the window must say hello with.</summary>
        public string Token { get; }

        public bool IsConnected => client != null;

        /// <summary>Time to wait for the interface thread, ms.</summary>
        public int UiTimeout = 30000;

        public event Action<string> Log;
        public event EventHandler Connected, Disconnected;

        /// <summary>After the window saved the study into the flowsheet.</summary>
        public event EventHandler Saved;

        public void Start()
        {
            if (running) return;
            listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            running = true;
            Viewer3D.FlowsheetLink.HazardAdded += OnAdded;
            Viewer3D.FlowsheetLink.HazardMoved += OnMoved;
            Viewer3D.FlowsheetLink.HazardPlaced += OnPlaced;
            ConsequenceFields.Hook();
            ConsequenceFields.Moved += OnFieldsMoved;
            acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "Consequence Studies link" };
            acceptThread.Start();
        }

        public void Stop()
        {
            if (!running) return;
            running = false;
            Viewer3D.FlowsheetLink.HazardAdded -= OnAdded;
            Viewer3D.FlowsheetLink.HazardMoved -= OnMoved;
            Viewer3D.FlowsheetLink.HazardPlaced -= OnPlaced;
            ConsequenceFields.Moved -= OnFieldsMoved;
            try { Send(new JObject { ["type"] = "bye" }); } catch (Exception) { }
            try { listener?.Stop(); } catch (Exception) { }
            DropClient();
            // the window is gone with the link, and with it the plants exported for it
            lock (exports)
            {
                foreach (var folder in exports) try { Directory.Delete(folder, true); } catch (Exception) { }
                exports.Clear();
            }
        }

        readonly List<string> exports = new List<string>();

        public void Dispose() => Stop();

        void AcceptLoop()
        {
            while (running)
            {
                TcpClient c;
                try { c = listener.AcceptTcpClient(); }
                catch (Exception) { if (!running) return; continue; }
                // one window at a time; a second one waits until the first leaves
                if (client != null) { try { c.Close(); } catch (Exception) { } continue; }
                var t = new Thread(() => Serve(c)) { IsBackground = true, Name = "Consequence Studies window" };
                t.Start();
            }
        }

        void Serve(TcpClient c)
        {
            try
            {
                c.NoDelay = true;
                var stream = c.GetStream();
                var reader = new StreamReader(stream, new UTF8Encoding(false));
                var w = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
                var first = reader.ReadLine();
                JObject hello = null;
                try { hello = first == null ? null : JObject.Parse(first); } catch (Exception) { }
                if (hello == null || (string)hello["type"] != "hello" || (string)hello["token"] != Token)
                {
                    Report("a window said hello without the token");
                    c.Close();
                    return;
                }
                lock (sendLock) { client = c; writer = w; }
                Reply(hello, Welcome());
                Connected?.Invoke(this, EventArgs.Empty);
                string line;
                while (running && (line = reader.ReadLine()) != null)
                {
                    JObject msg;
                    try { msg = JObject.Parse(line); } catch (Exception) { continue; }
                    Handle(msg);
                }
            }
            catch (Exception ex) { if (running) Report("the window left: " + ex.Message); }
            finally
            {
                if (ReferenceEquals(client, c)) { DropClient(); Disconnected?.Invoke(this, EventArgs.Empty); }
                else try { c.Close(); } catch (Exception) { }
            }
        }

        void DropClient()
        {
            lock (sendLock)
            {
                try { client?.Close(); } catch (Exception) { }
                client = null;
                writer = null;
            }
        }

        /// <summary>Sends a message to the window, when one is connected.</summary>
        public void Send(JObject message)
        {
            lock (sendLock)
            {
                if (writer == null) return;
                writer.WriteLine(message.ToString(Formatting.None));
            }
        }

        void Reply(JObject request, JObject data)
        {
            Send(new JObject { ["type"] = "reply", ["id"] = request["id"], ["ok"] = true, ["data"] = data ?? new JObject() });
        }

        void Fail(JObject request, string error)
        {
            Send(new JObject { ["type"] = "reply", ["id"] = request["id"], ["ok"] = false, ["error"] = error });
        }

        void Handle(JObject msg)
        {
            try
            {
                switch ((string)msg["type"])
                {
                    case "plant": Reply(msg, OnUi(Plant)); break;
                    case "streams": Reply(msg, OnUi(Streams)); break;
                    case "fluid": Reply(msg, OnUi(() => Fluid((string)msg["stream"]))); break;
                    case "load": Reply(msg, OnUi(Load)); break;
                    case "save": Reply(msg, OnUi(() => Save((string)msg["project"]))); Saved?.Invoke(this, EventArgs.Empty); break;
                    case "plantmodel": Reply(msg, PlantModel()); break;
                    case "layers": Reply(msg, OnUi(() => Layers(msg["layers"] as JObject))); break;
                    case "show3d": Reply(msg, OnUi(Show3D)); break;
                    default: Fail(msg, "unknown request " + (string)msg["type"]); break;
                }
            }
            catch (Exception ex)
            {
                Fail(msg, ex.InnerException?.Message ?? ex.Message);
            }
        }

        JObject Welcome()
        {
            return OnUi(() => new JObject
            {
                ["version"] = Version,
                ["flowsheet"] = FlowsheetName(fs),
                ["language"] = (DWSIM.GlobalSettings.Settings.UILanguage ?? "").Trim(),
                ["projectpath"] = ProjectPath(fs),
                ["propertypackage"] = DefaultPackage(fs),
            });
        }

        /// <summary>The name of the flowsheet: its file name, or its title when it isn't saved yet.</summary>
        public static string FlowsheetName(IFlowsheet fs)
        {
            try
            {
                var file = fs.FlowsheetOptions?.FilePath;
                if (!string.IsNullOrEmpty(file)) return Path.GetFileNameWithoutExtension(file);
                var name = fs.FlowsheetOptions?.SimulationName;
                return string.IsNullOrEmpty(name) ? "Simulation" : name;
            }
            catch (Exception) { return "Simulation"; }
        }

        /// <summary>
        /// Where the study's large results go: a project path next to the simulation file (the results are copied to
        /// the folder "&lt;name&gt;_results" beside it), or null when the flowsheet isn't saved yet.
        /// </summary>
        public static string ProjectPath(IFlowsheet fs)
        {
            try
            {
                var file = fs.FlowsheetOptions?.FilePath;
                if (string.IsNullOrEmpty(file)) return null;
                return Path.Combine(Path.GetDirectoryName(file) ?? "", Path.GetFileNameWithoutExtension(file) + ".dsproj");
            }
            catch (Exception) { return null; }
        }

        /// <summary>The saved data of the flowsheet's first property package, which the window's flashes use; null without one.</summary>
        static string DefaultPackage(IFlowsheet fs)
        {
            try
            {
                var pp = fs.PropertyPackages?.Values.FirstOrDefault() as ICustomXMLSerialization;
                return pp == null ? null : new XElement("PropertyPackage", pp.SaveData()).ToString(SaveOptions.DisableFormatting);
            }
            catch (Exception) { return null; }
        }

        /// <summary>The unit operations and streams of the flowsheet: id, tag, kind.</summary>
        JObject Plant()
        {
            var items = new JArray();
            foreach (var o in fs.SimulationObjects.Values)
            {
                var g = o.GraphicObject;
                if (g == null) continue;
                items.Add(new JObject
                {
                    ["id"] = o.Name,
                    ["tag"] = g.Tag,
                    ["kind"] = g.ObjectType.ToString(),
                });
            }
            return new JObject { ["items"] = items };
        }

        /// <summary>The material streams with a fluid: id, tag, T (K), P (Pa), mass flow (kg/s), vapor fraction.</summary>
        JObject Streams()
        {
            var list = new JArray();
            foreach (var o in fs.SimulationObjects.Values.OrderBy(x => x.GraphicObject?.Tag, StringComparer.CurrentCultureIgnoreCase))
            {
                if (o.GraphicObject == null || o.GraphicObject.ObjectType != ObjectType.MaterialStream) continue;
                var ms = o as IMaterialStream;
                if (ms == null) continue;
                list.Add(new JObject
                {
                    ["id"] = o.Name,
                    ["tag"] = o.GraphicObject.Tag,
                    ["temperature"] = Num(ms.GetTemperature()),
                    ["pressure"] = Num(ms.GetPressure()),
                    ["massflow"] = Num(ms.GetMassFlow()),
                    ["vaporfraction"] = Num(ms.Phases[2].Properties.molarfraction.GetValueOrDefault(double.NaN)),
                    ["calculated"] = o.Calculated,
                });
            }
            return new JObject { ["streams"] = list };
        }

        /// <summary>
        /// The fluid of a stream: compounds with mole fractions, T, P, mass flow and the property package's saved data,
        /// which the engine rebuilds to flash the same fluid.
        /// </summary>
        JObject Fluid(string id)
        {
            ISimulationObject o;
            if (string.IsNullOrEmpty(id) || !fs.SimulationObjects.TryGetValue(id, out o))
                o = fs.SimulationObjects.Values.FirstOrDefault(x => x.GraphicObject != null && x.GraphicObject.Tag == id);
            var ms = o as IMaterialStream;
            if (ms == null) throw new ArgumentException("The flowsheet doesn't have a material stream " + id + ".");
            var comps = new JArray();
            var mix = ms.Phases[0];
            foreach (var c in mix.Compounds.Values)
            {
                double x = c.MoleFraction.GetValueOrDefault();
                if (x <= 0) continue;
                comps.Add(new JObject
                {
                    ["name"] = c.Name,
                    ["molefraction"] = Num(x),
                    ["molarmass"] = Num(c.ConstantProperties.Molar_Weight / 1000.0),
                });
            }
            var pp = ((ISimulationObject)ms).PropertyPackage as ICustomXMLSerialization;
            string ppData = null;
            if (pp != null)
            {
                var el = new XElement("PropertyPackage", pp.SaveData());
                ppData = el.ToString(SaveOptions.DisableFormatting);
            }
            return new JObject
            {
                ["id"] = o.Name,
                ["tag"] = o.GraphicObject?.Tag,
                ["compounds"] = comps,
                ["temperature"] = Num(ms.GetTemperature()),
                ["pressure"] = Num(ms.GetPressure()),
                ["massflow"] = Num(ms.GetMassFlow()),
                ["molarmass"] = Num(mix.Properties.molecularWeight.GetValueOrDefault() / 1000.0),
                ["propertypackage"] = ppData,
                ["calculated"] = o.Calculated,
            };
        }

        /// <summary>The study kept in the flowsheet, with its field paths made full, the fields folder and the items whose fields aren't found.</summary>
        JObject Load()
        {
            JArray missing;
            string folder;
            var project = ConsequenceFields.Resolve(fs, out missing, out folder);
            return new JObject { ["project"] = project, ["folder"] = folder, ["missing"] = missing };
        }

        /// <summary>DWSIM wrote the simulation file and copied fields into its folder: the window takes their new paths.</summary>
        void OnFieldsMoved(IFlowsheet flowsheet, JObject paths)
        {
            if (flowsheet != fs) return;
            Send(new JObject { ["type"] = "fields", ["paths"] = paths, ["folder"] = ConsequenceFields.FolderFor(ConsequenceFields.SimulationPath(fs)) });
        }

        JObject Save(string project)
        {
            var extra = (IDictionary<string, object>)fs.ExtraProperties;
            if (string.IsNullOrEmpty(project)) extra.Remove(StorageKey);
            else extra[StorageKey] = project;
            return new JObject { ["saved"] = true };
        }

        /// <summary>
        /// The plant as an OBJ file (metres, z up, in the plant's frame, an object per item), exported by the DWSIM 3D
        /// program without a window; the study takes it as its obstacles.
        /// </summary>
        JObject PlantModel()
        {
            // streams alone don't make a plant: without equipment there isn't any geometry to export
            bool equipment = OnUi(() => fs.SimulationObjects.Values.Any(o => o.GraphicObject != null
                && o.GraphicObject.ObjectType != ObjectType.MaterialStream
                && o.GraphicObject.ObjectType != ObjectType.EnergyStream));
            if (!equipment) return new JObject { ["path"] = null };
            var plant = OnUi(() => Viewer3D.Fluent.Plant3D.Of(fs));
            DeleteOldExports();
            var folder = Path.Combine(PlantExportRoot, Guid.NewGuid().ToString("N").Substring(0, 8));
            lock (exports) exports.Add(folder);
            var path = plant.Export(Path.Combine(folder, "plant.obj"));
            return new JObject { ["path"] = path };
        }

        /// <summary>Shows the study's objects and results in DWSIM 3D (a hazard message), opening the window when it is closed.</summary>
        JObject Layers(JObject layers)
        {
            if (Viewer3D.Viewer3DSession.Of(fs) == null) Viewer3D.Viewer3DSession.Open(fs, Viewer3D.Viewer3DSession.GuiOf(fs));
            Viewer3D.FlowsheetLink.HazardFor(fs, layers ?? new JObject());
            return new JObject();
        }

        JObject Show3D()
        {
            var session = Viewer3D.Viewer3DSession.Of(fs);
            if (session == null) Viewer3D.Viewer3DSession.Open(fs, Viewer3D.Viewer3DSession.GuiOf(fs));
            else session.Raise();
            return new JObject();
        }

        void OnAdded(IFlowsheet flowsheet, string kind, double x, double y)
        {
            if (flowsheet != fs || kind == null || !kind.StartsWith(Prefix, StringComparison.Ordinal)) return;
            Send(new JObject { ["type"] = "placed", ["kind"] = kind, ["at"] = new JArray(x, y, 0.0), ["normal"] = null });
        }

        void OnMoved(IFlowsheet flowsheet, string id, double x, double y)
        {
            if (flowsheet != fs || id == null || !id.StartsWith(Prefix, StringComparison.Ordinal)) return;
            Send(new JObject { ["type"] = "moved", ["id"] = id, ["at"] = new JArray(x, y, 0.0), ["normal"] = null });
        }

        void OnPlaced(IFlowsheet flowsheet, string key, double x, double y, double z, double nx, double ny, double nz)
        {
            if (flowsheet != fs || key == null || !key.StartsWith(Prefix, StringComparison.Ordinal)) return;
            // a kind of the legend places a new item; an id moves one that is there
            bool isKind = key.IndexOf('/') < 0;
            Send(new JObject
            {
                ["type"] = isKind ? "placed" : "moved",
                [isKind ? "kind" : "id"] = key,
                ["at"] = new JArray(x, y, z),
                ["normal"] = new JArray(nx, ny, nz),
            });
        }

        /// <summary>Exports left behind by a DWSIM that didn't close its window (two days old or more).</summary>
        static void DeleteOldExports()
        {
            try
            {
                if (!Directory.Exists(PlantExportRoot)) return;
                foreach (var dir in Directory.GetDirectories(PlantExportRoot))
                    if (Directory.GetLastWriteTimeUtc(dir) < DateTime.UtcNow.AddDays(-2))
                        try { Directory.Delete(dir, true); } catch (Exception) { }
            }
            catch (Exception) { }
        }

        /// <summary>The study kept in a flowsheet, or null.</summary>
        public static string StoredProject(IFlowsheet fs)
        {
            var extra = (IDictionary<string, object>)fs.ExtraProperties;
            object value;
            return extra.TryGetValue(StorageKey, out value) ? value as string : null;
        }

        static JToken Num(double v) => double.IsNaN(v) || double.IsInfinity(v) ? JValue.CreateNull() : new JValue(v);

        /// <summary>Runs code on the interface thread and waits for its result.</summary>
        T OnUi<T>(Func<T> f)
        {
            Exception error = null;
            T result = default(T);
            using (var done = new ManualResetEventSlim(false))
            {
                fs.RunCodeOnUIThread(() =>
                {
                    try { result = f(); }
                    catch (Exception ex) { error = ex; }
                    finally { done.Set(); }
                });
                if (!done.Wait(UiTimeout)) throw new TimeoutException("the interface thread did not answer");
            }
            if (error != null) throw new InvalidOperationException(error.Message, error);
            return result;
        }

        void Report(string text)
        {
            try { Log?.Invoke(text); } catch (Exception) { }
        }
    }
}
