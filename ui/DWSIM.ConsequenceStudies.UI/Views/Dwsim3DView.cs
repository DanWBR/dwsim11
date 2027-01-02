using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Avalonia.Threading;
using DWSIM.ConsequenceStudies.Link;
using DWSIM.ConsequenceStudies.Models;
using Newtonsoft.Json.Linq;

namespace DWSIM.ConsequenceStudies.UI.Views
{
    /// <summary>
    /// The 3D view of the study: DWSIM 3D, through DWSIM. The window keeps the scene and sends it as layers (see
    /// <see cref="StudyLayers"/>) at most twice a second; DWSIM 3D draws the plant, the study's objects and the
    /// isosurfaces of the current frame, and hands back the points the user clicks and the detectors the user drags.
    /// Without a connection to DWSIM nothing is drawn.
    /// </summary>
    public sealed class Dwsim3DView
    {
        readonly Func<DwsimLinkClient?> link;
        readonly DispatcherTimer timer;
        Scene3D? scene;
        DispersionFrame? frame;
        bool picking, dirty, sending;
        string? selectedId;

        public Dwsim3DView(Func<DwsimLinkClient?> link)
        {
            this.link = link;
            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            timer.Tick += async (_, _) => await FlushAsync();
        }

        /// <summary>A point the user clicked in DWSIM 3D while picking: the place (m, scene frame, z up) and the surface's outward normal.</summary>
        internal event Action<Vector3, Vector3>? PickCompleted;

        /// <summary>A gas detector the user dragged in DWSIM 3D: its id and its new place (m).</summary>
        internal event Action<string, Vector3>? DetectorMoved;

        /// <summary>The last error of a send, or null.</summary>
        public string? LastError { get; private set; }

        public void PopulateScene(Scene3D? s) { scene = s; Invalidate(); }

        public void RefreshEnvironment() => Invalidate();

        public void RequestNextFrameRendering() => Invalidate();

        public void EnterPickMode() { picking = true; Invalidate(); }

        public void ExitPickMode() { picking = false; Invalidate(); }

        /// <summary>Marks an object of the study in DWSIM 3D (its id), or none.</summary>
        public void Select(string? id) { if (selectedId == id) return; selectedId = id; Invalidate(); }

        public void UpdateDispersionFrame(double[,,] field, List<DispersionThreshold> thresholds, double domainHalf, double centerX = 0, double centerY = 0)
        {
            frame = new DispersionFrame { Field = field, Thresholds = thresholds, DomainHalf = domainHalf, CenterX = centerX, CenterY = centerY };
            Invalidate();
        }

        public void ClearDispersionFrame() { frame = null; Invalidate(); }

        /// <summary>DWSIM 3D keeps its own camera; the presets of the study keep the default view.</summary>
        public CameraPreset SaveCameraPreset(string name) => new CameraPreset { Name = name };

        public void ApplyCameraPreset(CameraPreset preset) { }

        public void ResetView() { }

        /// <summary>DWSIM 3D takes its own pictures; the window doesn't capture one.</summary>
        public Task<byte[]?> CaptureFrameAsync() => Task.FromResult<byte[]?>(null);

        /// <summary>A message of DWSIM that isn't a reply: the points and the drags of DWSIM 3D.</summary>
        public void OnDwsimMessage(JObject msg)
        {
            var type = (string?)msg["type"];
            var at = msg["at"] as JArray;
            if (at == null || at.Count < 3) return;
            var p = new Vector3((float)(double)at[0], (float)(double)at[1], (float)(double)at[2]);
            var n = msg["normal"] is JArray na && na.Count >= 3
                ? new Vector3((float)(double)na[0], (float)(double)na[1], (float)(double)na[2])
                : Vector3.UnitZ;
            if (type == "placed" && (string?)msg["kind"] == StudyLayers.PointKind)
                Dispatcher.UIThread.Post(() => { picking = false; Invalidate(); PickCompleted?.Invoke(p, n); });
            else if (type == "moved" && ((string?)msg["id"] ?? "").StartsWith(StudyLayers.DetectorPrefix, StringComparison.Ordinal))
            {
                var id = ((string)msg["id"]!).Substring(StudyLayers.DetectorPrefix.Length);
                Dispatcher.UIThread.Post(() => DetectorMoved?.Invoke(id, p));
            }
        }

        void Invalidate()
        {
            dirty = true;
            if (!timer.IsEnabled) timer.Start();
        }

        /// <summary>Sends the layers now, when they changed.</summary>
        public async Task FlushAsync()
        {
            timer.Stop();
            var client = link();
            if (!dirty || sending || client == null || scene == null) return;
            dirty = false;
            sending = true;
            try
            {
                var s = scene; var f = frame; var pick = picking; var sel = selectedId;
                var layers = await Task.Run(() => StudyLayers.Build(s, f, pick, sel));
                await client.SendLayersAsync(layers);
                LastError = null;
            }
            catch (Exception ex) { LastError = ex.Message; }
            finally
            {
                sending = false;
                if (dirty) timer.Start();
            }
        }
    }
}
