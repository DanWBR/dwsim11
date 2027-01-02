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
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using DWSIM.Interfaces;
using DWSIM.Interfaces.Enums;
using DWSIM.Localization;
using DWSIM.Extensions.SolidCraft.Viewer3D;

namespace DWSIM.Extensions.SolidCraft.ConsequenceStudies
{
    /// <summary>
    /// The Consequence Studies window of a flowsheet: the link DWSIM listens on and the process of the window. One
    /// session per flowsheet; it closes when the window exits or the flowsheet closes.
    /// </summary>
    public sealed class ConsequenceSession
    {
        static readonly object sessionsLock = new object();
        static readonly List<ConsequenceSession> sessions = new List<ConsequenceSession>();

        readonly IFlowsheet fs;
        readonly FlowsheetCloseCheck closing;
        Timer watch;
        bool closed;

        public ConsequenceLink Link { get; private set; }
        public Process Window { get; private set; }

        ConsequenceSession(IFlowsheet flowsheet, object flowsheetGui)
        {
            fs = flowsheet;
            closing = new FlowsheetCloseCheck(flowsheet, flowsheetGui);
        }

        /// <summary>The name of the window's program, without the extension.</summary>
        public const string ProgramName = "DWSIM.ConsequenceStudies.UI";

        /// <summary>
        /// Where the window's program is: the file the DWSIM_CONSEQUENCE environment variable names, the folder
        /// "consequence" of the classic edition (a self-contained copy), or the folder of DWSIM itself (the
        /// cross-platform edition, which shares its runtime). Null when it isn't installed.
        /// </summary>
        public static string Executable()
        {
            var env = Environment.GetEnvironmentVariable("DWSIM_CONSEQUENCE");
            if (!string.IsNullOrEmpty(env) && File.Exists(env)) return env;
            var exe = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? ProgramName + ".exe" : ProgramName;
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            foreach (var candidate in new[] { Path.Combine(baseDir, "consequence", exe), Path.Combine(baseDir, exe) })
                if (File.Exists(candidate)) return candidate;
            return null;
        }

        /// <summary>The window's command line: the port and the token of the link, and the language of DWSIM.</summary>
        public static string Arguments(ConsequenceLink link)
        {
            var lang = (DWSIM.GlobalSettings.Settings.UILanguage ?? "").Trim();
            return "--dwsim-port=" + link.Port + " --dwsim-token=" + link.Token + (lang.Length > 0 ? " --lang=" + lang : "");
        }

        /// <summary>Opens the window of a flowsheet, or brings it to the front when it is open. Returns null when it could not start.</summary>
        public static ConsequenceSession Open(IFlowsheet fs, object flowsheetGui = null)
        {
            if (fs == null) return null;
            lock (sessionsLock)
            {
                var open = sessions.Find(s => s.fs == fs);
                if (open != null && open.Window != null && !open.Window.HasExited)
                {
                    open.Raise();
                    return open;
                }
                open?.Close();
            }

            var exe = Executable();
            if (exe == null)
            {
                Report(fs, L10n.T("Consequence Studies isn't installed with this copy of DWSIM."), IFlowsheet.MessageType.GeneralError);
                return null;
            }

            var session = new ConsequenceSession(fs, flowsheetGui);
            try
            {
                session.Link = new ConsequenceLink(fs);
                session.Link.Log += text => Report(fs, text, IFlowsheet.MessageType.Warning);
                session.Link.Start();
                var psi = new ProcessStartInfo(exe, Arguments(session.Link))
                {
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(exe),
                };
                session.Window = Process.Start(psi);
                session.Window.EnableRaisingEvents = true;
                session.Window.Exited += (s, e) => session.Close();
            }
            catch (Exception ex)
            {
                session.Close();
                Report(fs, L10n.T("Could not open Consequence Studies: {0}", ex.Message), IFlowsheet.MessageType.GeneralError);
                return null;
            }

            session.watch = new Timer(_ => session.Check(), null, 2000, 2000);
            lock (sessionsLock) sessions.Add(session);
            return session;
        }

        /// <summary>The session of a flowsheet, when its window is open.</summary>
        public static ConsequenceSession Of(IFlowsheet fs)
        {
            lock (sessionsLock) return sessions.Find(s => s.fs == fs);
        }

        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        static extern bool IsIconic(IntPtr hWnd);

        /// <summary>Brings the window to the front (on Windows DWSIM does it; elsewhere the window gets a "raise" message).</summary>
        public void Raise()
        {
            try
            {
                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) && Window != null && !Window.HasExited)
                {
                    Window.Refresh();
                    var h = Window.MainWindowHandle;
                    if (h != IntPtr.Zero)
                    {
                        if (IsIconic(h)) ShowWindow(h, 9);
                        SetForegroundWindow(h);
                        return;
                    }
                }
            }
            catch (Exception) { }
            try { Link?.Send(new Newtonsoft.Json.Linq.JObject { ["type"] = "raise" }); } catch (Exception) { }
        }

        /// <summary>Closes the link; the window quits when the link says bye, and a stuck one is stopped.</summary>
        public void Close()
        {
            lock (this)
            {
                if (closed) return;
                closed = true;
            }
            try { watch?.Dispose(); } catch (Exception) { }
            try { Link?.Stop(); } catch (Exception) { }
            try { if (Window != null && !Window.HasExited && !Window.WaitForExit(5000)) Window.Kill(); } catch (Exception) { }
            lock (sessionsLock) sessions.Remove(this);
        }

        void Check()
        {
            if (closed) return;
            try
            {
                if (Window != null && Window.HasExited) { Close(); return; }
                if (closing.Closed()) Close();
            }
            catch (Exception) { }
        }

        static void Report(IFlowsheet fs, string text, IFlowsheet.MessageType type)
        {
            try { fs.RunCodeOnUIThread(() => { try { fs.ShowMessage(text, type); } catch (Exception) { } }); }
            catch (Exception) { }
        }
    }

    /// <summary>Consequence Studies > Open Consequence Studies: the window of the flowsheet's studies.</summary>
    public class ConsequenceStudiesExtender : IExtender, IExtender3, IExtender6
    {
        IFlowsheet Flowsheet;
        object FlowsheetGui;

        public string ID => "b5e2a9c4-7d31-4f6e-8a0b-3c9d1e7f5a26";

        public string DisplayText => "Open Consequence Studies";

        public byte[] DisplayImage => PlantModelExtender.Icon();

        public int InsertAtPosition => -1;

        public void SetMainWindow(object mainwindow) { }

        public void SetFlowsheet(IFlowsheet form) => Flowsheet = form;

        public void SetFlowsheetGUI(object flowsheetGui) => FlowsheetGui = flowsheetGui;

        public void ReleaseResources()
        {
            Flowsheet = null;
            FlowsheetGui = null;
        }

        public void Run()
        {
            var fs = Flowsheet;
            if (fs == null) return;
            var gui = FlowsheetGui;
            var shown = gui?.GetType().GetProperty("FlowsheetObject")?.GetValue(gui);
            ConsequenceSession.Open(fs, shown == null || ReferenceEquals(shown, fs) ? gui : null);
        }
    }

    /// <summary>The Consequence Studies menu of the flowsheet (a collection filed under NewItem gets a top-level menu).</summary>
    public class ConsequenceStudiesMenu : IExtenderCollection, IExtenderCollection2
    {
        // DWSIM creates the menu when it loads the extension: from then on, a simulation file that it writes takes the
        // fields of its study along
        public ConsequenceStudiesMenu() => ConsequenceFields.Hook();

        public string ID => "4f1c8e6a-2b9d-4a73-9e05-d8b7c1a6f342";

        public string Description => "Dispersion, fire and explosion studies on the plant, with the fluids of the flowsheet";

        public string DisplayText => L10n.Key("Menu/Consequence Studies", "Consequence Studies");

        public ExtenderCategory Category => ExtenderCategory.NewItem;

        public ExtenderLevel Level => ExtenderLevel.FlowsheetWindow;

        public List<IExtender> Collection { get; } = new List<IExtender> { new ConsequenceStudiesExtender() };

        /// <summary>Next to CAD Tools.</summary>
        public int InsertAtPosition => 10;

        public void SetMenuItem(object menuitem) { }
    }
}
