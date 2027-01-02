using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DWSIM.ConsequenceStudies.Core;
using DWSIM.ConsequenceStudies.Models;
using Newtonsoft.Json.Linq;

namespace DWSIM.ConsequenceStudies.Link
{
    /// <summary>A concentration field the window shows in DWSIM 3D: the field, its levels and where its grid stands.</summary>
    public sealed class DispersionFrame
    {
        public double[,,] Field;
        public List<DispersionThreshold> Thresholds;
        /// <summary>Half the width of the grid, m; the cells are cubes of 2 * DomainHalf / nx, from the ground up.</summary>
        public double DomainHalf;
        public double CenterX, CenterY;
    }

    /// <summary>
    /// The study as the layers of DWSIM 3D: a hazard message (see DWSIM's SceneProtocol.Hazard) with the study's objects
    /// (release sources, fires, ignitions, gas detectors, monitors, the domain and the wind) and its results (the
    /// isosurfaces of a concentration field at its levels). DWSIM 3D works in mm in the plant's frame (x east, y north,
    /// z up), and the study's scene uses the same frame in metres. Kinds and ids of the items the user can place or move
    /// start with "cs:" (DWSIM hands those back to the window).
    /// </summary>
    public static class StudyLayers
    {
        const double MM = 1000.0;

        /// <summary>The kind the legend offers while the window waits for a point in DWSIM 3D.</summary>
        public const string PointKind = "cs:point";

        /// <summary>The id prefix of a gas detector (the user drags detectors in DWSIM 3D).</summary>
        public const string DetectorPrefix = "cs:det/";

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static JArray P(double x, double y, double z) => new JArray(Math.Round(x * MM, 1), Math.Round(y * MM, 1), Math.Round(z * MM, 1));

        static string Hex(Geometry.Color c) => "#" + c.R.ToString("x2") + c.G.ToString("x2") + c.B.ToString("x2");

        /// <summary>The hazard message of the study. <paramref name="picking"/> adds a "place a point" kind to the legend.</summary>
        public static JObject Build(Scene3D scene, DispersionFrame frame = null, bool picking = false, string selectedId = null)
        {
            var items = new JArray();
            var legend = new JArray();
            if (scene == null) return new JObject { ["title"] = "Consequence Studies", ["items"] = items };

            const string srcColor = "#1971c2", fireColor = "#e8590c", ignColor = "#f08c00", detColor = "#ae3ec9", monColor = "#2b8a3e", selColor = "#e03131";

            foreach (var s in scene.TopLevelSources ?? new List<ReleaseSource3D>())
            {
                if (s == null || !s.IsVisible || s.Position == null) continue;
                var d = s.ReleaseDirection;
                var sel = s.Id == selectedId;
                items.Add(new JObject { ["kind"] = "spray", ["at"] = P(s.Position.X, s.Position.Y, s.Position.Z), ["dir"] = new JArray(d.X, d.Y, d.Z) });
                items.Add(new JObject { ["kind"] = "label", ["at"] = P(s.Position.X, s.Position.Y, s.Position.Z + 1.5), ["text"] = s.Name ?? "", ["color"] = sel ? selColor : srcColor });
            }
            if ((scene.TopLevelSources?.Count ?? 0) > 0) legend.Add(new JObject { ["color"] = srcColor, ["text"] = "Release sources" });

            var fires = scene.FireScenario?.Sources ?? new List<FireSource>();
            foreach (var f in fires)
            {
                if (f == null || !f.IsVisible || f.Position == null) continue;
                var sel = f.Id == selectedId;
                if (f.Kind == FireKind.Pool && f.PoolDiameterM > 0)
                    items.Add(new JObject { ["kind"] = "ring", ["at"] = P(f.Position.X, f.Position.Y, 0), ["r"] = f.PoolDiameterM / 2 * MM, ["color"] = sel ? selColor : fireColor, ["text"] = f.Name ?? "" });
                else
                    items.Add(new JObject { ["kind"] = "label", ["at"] = P(f.Position.X, f.Position.Y, f.Position.Z + 1.5), ["text"] = f.Name ?? "", ["color"] = sel ? selColor : fireColor });
            }
            if (fires.Count > 0) legend.Add(new JObject { ["color"] = fireColor, ["text"] = "Fire sources" });

            foreach (var g in scene.Ignitions ?? new List<IgnitionEvent>())
            {
                if (g == null || !g.IsVisible || g.Position == null) continue;
                items.Add(new JObject { ["kind"] = "label", ["at"] = P(g.Position.X, g.Position.Y, g.Position.Z + 1.0), ["text"] = g.Name ?? "", ["color"] = g.Id == selectedId ? selColor : ignColor });
            }
            if ((scene.Ignitions?.Count ?? 0) > 0) legend.Add(new JObject { ["color"] = ignColor, ["text"] = "Ignitions" });

            foreach (var det in scene.GasDetectors ?? new List<GasDetector3D>())
            {
                if (det == null || det.Position == null) continue;
                items.Add(new JObject
                {
                    ["kind"] = "detector",
                    ["id"] = DetectorPrefix + det.Id,
                    ["type"] = "gas",
                    ["at"] = P(det.Position.X, det.Position.Y, det.Position.Z),
                    ["r"] = 0.5 * MM,
                    ["color"] = det.Id == selectedId ? selColor : detColor,
                    ["text"] = det.Name ?? "",
                    ["movable"] = true,
                });
            }
            if ((scene.GasDetectors?.Count ?? 0) > 0) legend.Add(new JObject { ["color"] = detColor, ["text"] = "Gas detectors" });

            foreach (var m in scene.MonitorPoints ?? new List<MonitorPoint3D>())
            {
                if (m == null || m.Position == null) continue;
                items.Add(new JObject { ["kind"] = "label", ["at"] = P(m.Position.X, m.Position.Y, m.Position.Z + 1.0), ["text"] = m.Name ?? "", ["color"] = m.Id == selectedId ? selColor : monColor });
            }
            if ((scene.MonitorPoints?.Count ?? 0) > 0) legend.Add(new JObject { ["color"] = monColor, ["text"] = "Monitors" });

            // the domain of the active scenario, on the ground
            var scen = scene.DispersionScenarios != null && scene.ActiveScenarioIndex >= 0 && scene.ActiveScenarioIndex < scene.DispersionScenarios.Count
                ? scene.DispersionScenarios[scene.ActiveScenarioIndex] : null;
            if (scen != null && scen.DomainSizeM > 0)
            {
                double h = scen.DomainSizeM;
                items.Add(new JObject
                {
                    ["kind"] = "polyline",
                    ["closed"] = true,
                    ["color"] = "#868e96",
                    ["text"] = "Domain",
                    ["points"] = new JArray(P(-h, -h, 0.1), P(h, -h, 0.1), P(h, h, 0.1), P(-h, h, 0.1)),
                });
            }

            // the results: an isosurface of the field at each visible level
            if (frame?.Field != null && frame.Thresholds != null)
            {
                int nx = frame.Field.GetLength(0);
                double cell = 2.0 * frame.DomainHalf / nx;
                foreach (var th in frame.Thresholds)
                {
                    if (th == null || !th.Visible || th.ConcentrationValue <= 0) continue;
                    var iso = PortableMarchingCubes.GenerateIsosurface(frame.Field, th.ConcentrationValue,
                        frame.CenterX - frame.DomainHalf, frame.CenterY - frame.DomainHalf, 0, cell, cell, cell);
                    if (iso == null) continue;
                    var v = new JArray();
                    foreach (var c in iso.Value.Positions) v.Add(Math.Round(c * MM, 1));
                    var color = Hex(th.UseCloudAppearance ? th.CloudColor : th.Color);
                    items.Add(new JObject
                    {
                        ["kind"] = "mesh",
                        ["vertices"] = v,
                        ["triangles"] = new JArray(iso.Value.Indices),
                        ["color"] = color,
                        ["alpha"] = Math.Max(0.1, Math.Min(0.9, th.Opacity)),
                    });
                    legend.Add(new JObject { ["color"] = color, ["text"] = th.Name ?? th.ConcentrationValue.ToString("G4", Inv) });
                }
            }

            var msg = new JObject { ["title"] = string.IsNullOrEmpty(scene.Name) ? "Consequence Studies" : scene.Name, ["items"] = items };
            var meteo = scen?.Meteo ?? scene.GeneralSettings?.DefaultMeteo;
            if (meteo != null && meteo.WindSpeed > 0)
            {
                // the wind blows from WindDirectionDeg (0 north, 90 east); "to" points where it goes
                double a = (meteo.WindDirectionDeg + 180.0) * Math.PI / 180.0;
                msg["wind"] = new JObject { ["to"] = new JArray(Math.Sin(a), Math.Cos(a), 0.0), ["speed"] = meteo.WindSpeed };
            }
            var leg = new JObject { ["title"] = "Consequence Studies", ["items"] = legend };
            if (picking)
                leg["add"] = new JObject
                {
                    ["title"] = "Place",
                    ["hint"] = "Click a surface of the plant or the ground.",
                    ["kinds"] = new JArray(new JObject { ["key"] = PointKind, ["text"] = "Point" }),
                };
            msg["legend"] = leg;
            return msg;
        }
    }
}
