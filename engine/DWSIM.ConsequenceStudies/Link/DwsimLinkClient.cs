using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DWSIM.ConsequenceStudies.Link
{
    /// <summary>
    /// The window's end of the connection to DWSIM (DWSIM's end is ConsequenceLink, in the SolidCraft extension): one
    /// JSON object per line over a local socket. The window says hello with the token DWSIM gave it on the command
    /// line, then sends requests with an id and waits for the reply with the same id. DWSIM keeps the study in the
    /// flowsheet and gives the fluids of its streams.
    /// </summary>
    public sealed class DwsimLinkClient : IDisposable
    {
        public const int Version = 1;

        readonly ConcurrentDictionary<long, TaskCompletionSource<JObject>> pending = new ConcurrentDictionary<long, TaskCompletionSource<JObject>>();
        readonly object sendLock = new object();
        TcpClient client;
        StreamWriter writer;
        Thread readThread;
        long nextId;

        /// <summary>The flowsheet's name, from the welcome.</summary>
        public string FlowsheetName { get; private set; } = "";

        /// <summary>DWSIM's interface language, from the welcome.</summary>
        public string Language { get; private set; } = "";

        public bool IsConnected => client != null && client.Connected;

        /// <summary>Time to wait for a reply, ms.</summary>
        public int Timeout = 60000;

        /// <summary>A message that isn't a reply (bye, raise, and the 3D events later).</summary>
        public event Action<JObject> MessageReceived;

        /// <summary>The connection closed.</summary>
        public event Action Closed;

        /// <summary>The port and the token of the command line (--dwsim-port=, --dwsim-token=), or null when the window runs on its own.</summary>
        public static (int port, string token)? FromArguments(IEnumerable<string> args)
        {
            int port = 0; string token = null;
            foreach (var a in args ?? Array.Empty<string>())
            {
                if (a.StartsWith("--dwsim-port=", StringComparison.Ordinal)) int.TryParse(a.Substring(13), out port);
                else if (a.StartsWith("--dwsim-token=", StringComparison.Ordinal)) token = a.Substring(14);
            }
            return port > 0 && !string.IsNullOrEmpty(token) ? (port, token) : ((int, string)?)null;
        }

        /// <summary>Connects and says hello; returns the welcome data.</summary>
        public async Task<JObject> ConnectAsync(int port, string token, CancellationToken cancel = default)
        {
            client = new TcpClient { NoDelay = true };
            await client.ConnectAsync("127.0.0.1", port, cancel).ConfigureAwait(false);
            var stream = client.GetStream();
            writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
            var reader = new StreamReader(stream, new UTF8Encoding(false));
            readThread = new Thread(() => ReadLoop(reader)) { IsBackground = true, Name = "DWSIM link" };
            readThread.Start();
            var welcome = await RequestAsync("hello", new JObject { ["token"] = token, ["version"] = Version }, cancel).ConfigureAwait(false);
            FlowsheetName = (string)welcome["flowsheet"] ?? "";
            Language = (string)welcome["language"] ?? "";
            return welcome;
        }

        void ReadLoop(StreamReader reader)
        {
            try
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    JObject msg;
                    try { msg = JObject.Parse(line); } catch (JsonException) { continue; }
                    if ((string)msg["type"] == "reply" && msg["id"] != null && pending.TryRemove((long)msg["id"], out var tcs))
                    {
                        if ((bool?)msg["ok"] == true) tcs.TrySetResult(msg["data"] as JObject ?? new JObject());
                        else tcs.TrySetException(new InvalidOperationException((string)msg["error"] ?? "DWSIM refused the request."));
                    }
                    else MessageReceived?.Invoke(msg);
                }
            }
            catch (Exception) { }
            finally
            {
                foreach (var kv in pending) kv.Value.TrySetException(new IOException("The connection to DWSIM closed."));
                pending.Clear();
                Closed?.Invoke();
            }
        }

        /// <summary>Sends a request and waits for its reply's data.</summary>
        public async Task<JObject> RequestAsync(string type, JObject fields = null, CancellationToken cancel = default)
        {
            if (writer == null) throw new InvalidOperationException("The window isn't connected to DWSIM.");
            long id = Interlocked.Increment(ref nextId);
            var msg = fields != null ? (JObject)fields.DeepClone() : new JObject();
            msg["type"] = type;
            msg["id"] = id;
            var tcs = new TaskCompletionSource<JObject>(TaskCreationOptions.RunContinuationsAsynchronously);
            pending[id] = tcs;
            lock (sendLock) writer.WriteLine(msg.ToString(Formatting.None));
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                timeout.CancelAfter(Timeout);
                using (timeout.Token.Register(() => tcs.TrySetCanceled()))
                    return await tcs.Task.ConfigureAwait(false);
            }
        }

        /// <summary>The material streams of the flowsheet (id, tag, temperature, pressure, mass flow, vapor fraction).</summary>
        public async Task<JArray> StreamsAsync() => (JArray)(await RequestAsync("streams").ConfigureAwait(false))["streams"] ?? new JArray();

        /// <summary>The fluid of a stream: compounds, mole fractions, state and the property package's saved data.</summary>
        public Task<JObject> FluidAsync(string streamIdOrTag) => RequestAsync("fluid", new JObject { ["stream"] = streamIdOrTag });

        /// <summary>The study kept in the flowsheet (the project XML), or null.</summary>
        public async Task<string> LoadProjectAsync() => (string)(await LoadStudyAsync().ConfigureAwait(false))["project"];

        /// <summary>
        /// The study kept in the flowsheet ("project", with its field paths made full), the folder of its fields next to
        /// the simulation file ("folder") and the items whose fields aren't found there ("missing": kind, id, name, path).
        /// </summary>
        public Task<JObject> LoadStudyAsync() => RequestAsync("load");

        /// <summary>Keeps the study in the flowsheet; it is written with the simulation when DWSIM saves it.</summary>
        public Task SaveProjectAsync(string projectXml) => RequestAsync("save", new JObject { ["project"] = projectXml });

        /// <summary>The plant as an OBJ file (metres, z up, in the plant's frame), exported by DWSIM 3D; returns its path.</summary>
        public async Task<string> PlantModelAsync()
        {
            var old = Timeout;
            Timeout = Math.Max(Timeout, 330000); // the export runs the DWSIM 3D program, up to 300 s
            try { return (string)(await RequestAsync("plantmodel").ConfigureAwait(false))["path"]; }
            finally { Timeout = old; }
        }

        /// <summary>Shows the study's layers (a hazard message of DWSIM 3D, see <see cref="StudyLayers"/>) in DWSIM 3D.</summary>
        public Task SendLayersAsync(JObject layers) => RequestAsync("layers", new JObject { ["layers"] = layers });

        /// <summary>Opens the DWSIM 3D window of the flowsheet, or brings it to the front.</summary>
        public Task Show3DAsync() => RequestAsync("show3d");

        public void Dispose()
        {
            try { client?.Close(); } catch (Exception) { }
            client = null;
            writer = null;
        }
    }
}
