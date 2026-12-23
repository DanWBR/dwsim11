//    The chart of the monitored variables of an integrator, as the flowsheet draws it.
//
//    Each variable had an axis of its own, side by side. The column cases monitor 23 variables, and
//    their axes took the whole chart, so the plot area was gone and no curve was drawn. The variables
//    are now drawn in stacked panes, one for each unit.

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OxyPlot;
using OxyPlot.Axes;
using OxyPlot.Series;
using SkiaSharp;
using DWSIM.Drawing.SkiaSharp.GraphicObjects.Charts;
using DWSIM.DynamicsManager;
using DWSIM.Interfaces;

namespace DWSIM.Engine.SmokeTests
{
    [TestFixture]
    public class DynamicsChartTests
    {
        static readonly (string Name, string Units, double Value)[] Column =
        {
            ("condenser level", "m", 0.76), ("sump level", "m", 0.96), ("feed tray level", "m", 0.05),
            ("reboiler tray level", "m", 0.06), ("top pressure", "Pa", 118466), ("bottom pressure", "Pa", 128616),
            ("condenser temperature", "K", 358.4), ("feed tray temperature", "K", 373.2),
            ("reboiler temperature", "K", 391.5), ("distillate valve opening", "", 52), ("bottoms valve opening", "", 31),
            ("condenser duty", "kW", 5285), ("reboiler duty", "kW", 5427), ("feed mass flow", "kg/s", 8.5),
            ("distillate mass flow", "kg/s", 3.3), ("bottoms mass flow", "kg/s", 3.9),
            ("distillate benzene fraction", "", 0.95), ("bottoms toluene fraction", "", 0.94),
            ("vapor to condenser", "mol/s", 170), ("reflux", "mol/s", 128), ("distillate draw", "kg/s", 3.3),
            ("bottoms draw", "kg/s", 3.9), ("bottoms pressure", "Pa", 135874),
        };

        static IFlowsheet Flowsheet(int variables, Action<MonitoredVariable> change = null)
        {
            DWSIM.GlobalSettings.Settings.AutomationMode = true;
            var fs = new DWSIM.Automation.Automation3().CreateFlowsheet();
            var g = new Integrator { ID = "i", Description = "Feed step" };
            foreach (var v in Column.Take(variables))
            {
                var mv = new MonitoredVariable { ID = v.Name + " id", Description = v.Name, PropertyUnits = v.Units };
                change?.Invoke(mv);
                g.MonitoredVariables.Add(mv);
            }
            for (var t = 0; t <= 206; t += 2)
                g.MonitoredVariableValues.Add(TimeSpan.FromSeconds(t).Ticks, Column.Take(variables)
                    .Select((v, i) => (IDynamicsMonitoredVariable)new MonitoredVariable
                    {
                        PropertyValue = (v.Value * (1 + 0.05 * Math.Sin(t / 30.0 + i))).ToString("R", CultureInfo.InvariantCulture)
                    }).ToList());
            fs.DynamicsManager.IntegratorList.Clear();
            fs.DynamicsManager.IntegratorList.Add(g.ID, g);
            return fs;
        }

        static PlotModel Model(IFlowsheet fs) => (PlotModel)fs.DynamicsManager.GetChartModel(fs, "i");

        static LinearAxis[] Panes(PlotModel m) => m.Axes.OfType<LinearAxis>().Where(a => a.Position == AxisPosition.Left).ToArray();

        [TestCase(2)]
        [TestCase(5)]
        [TestCase(23)]
        public void TheChartKeepsRoomForTheCurves(int variables)
        {
            const int width = 620, height = 420;
            var fs = Flowsheet(variables);
            using var bmp = new SKBitmap(width + 2, height + 2);
            using var canvas = new SKCanvas(bmp);
            canvas.Clear(SKColors.White);
            new OxyPlotGraphic(0, 0, width, height) { Flowsheet = fs, OwnerID = "Dynamic Mode Integrators", ModelName = "Feed step" }.Draw(canvas);
            var dir = Environment.GetEnvironmentVariable("DWSIM_CHART_SHOTS");
            if (!string.IsNullOrEmpty(dir))
                using (var f = File.Create(Path.Combine(dir, $"chart{variables}.png")))
                    bmp.Encode(f, SKEncodedImageFormat.Png, 100);

            var model = Model(fs);
            var rc = new DWSIM.Drawing.SkiaSharp.Renderers.SKCanvasRenderContext(1.0);
            rc.SetTarget(canvas);
            ((IPlotModel)model).Update(true);
            ((IPlotModel)model).Render(rc, width, height);
            TestContext.Out.WriteLine($"plot area {model.PlotArea.Width:0} x {model.PlotArea.Height:0}, {Panes(model).Length} panes");
            Assert.That(model.PlotArea.Width, Is.GreaterThan(0.5 * width));
            Assert.That(model.PlotArea.Height, Is.GreaterThan(0.5 * height));
            Assert.That(model.Series, Has.Count.EqualTo(variables));
        }

        [Test]
        public void TheVariablesOfAUnitShareAPaneAndThePanesDoNotOverlap()
        {
            var model = Model(Flowsheet(23));
            var panes = Panes(model);

            // m, Pa, K, valve openings, kW, kg/s, fractions, mol/s
            Assert.That(panes, Has.Length.EqualTo(8));
            for (var i = 1; i < panes.Length; i++)
                Assert.That(panes[i].EndPosition, Is.LessThanOrEqualTo(panes[i - 1].StartPosition + 1e-9));

            string AxisOf(string name) => model.Series.Cast<LineSeries>().Single(s => s.Title.StartsWith(name)).YAxisKey;
            Assert.That(AxisOf("sump level"), Is.EqualTo(AxisOf("condenser level")));
            Assert.That(AxisOf("bottoms pressure"), Is.EqualTo(AxisOf("top pressure")));
            Assert.That(AxisOf("distillate benzene fraction"), Is.Not.EqualTo(AxisOf("distillate valve opening")));
        }

        [Test]
        public void AVariableWithItsOwnLimitsHasItsOwnPane()
        {
            var model = Model(Flowsheet(4, v =>
            {
                if (v.Description == "sump level") { v.MinimumChartAxisValue = 0; v.MaximumChartAxisValue = 2; }
            }));
            var panes = Panes(model);
            Assert.That(panes, Has.Length.EqualTo(2));
            Assert.That(panes.Single(p => p.Maximum == 2.0).Minimum, Is.EqualTo(0.0));
        }
    }
}
