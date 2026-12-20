//    Copyright 2026 Daniel Wagner Oliveira de Medeiros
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
using System.Text;
using System.Threading;
using DWSIM.Automation.DynamicRunner.Wizards;
using DWSIM.GlobalSettings;
using DWSIM.Interfaces;
using DWSIM.SharedClasses.DataRegression.Files;
using DWSIM.SharedClasses.DataRegression.Models;
using DWSIM.SharedClasses.DataRegression.Study;
using NUnit.Framework;

namespace DWSIM.Engine.SmokeTests
{
    /// <summary>
    /// Regressions that fit more than one data set at once: VLE, activity coefficients at infinite dilution and
    /// azeotropes, with constant and temperature-dependent parameters. The validation uses published data of
    /// 1-propanol + water from the ThermoML archive of NIST TRC.
    /// </summary>
    [TestFixture]
    public class DataRegressionDataSetsTests
    {
        [OneTimeSetUp]
        public void Setup()
        {
            Settings.AutomationMode = true;
            Settings.InspectorEnabled = false;
            Settings.CultureInfo = "en";
            FlowsheetBase.FlowsheetBase.AddPropPacks();
        }

        private static DWSIM.DynamicRunner.Flowsheet _fs;

        private static DWSIM.DynamicRunner.Flowsheet Flowsheet()
        {
            if (_fs != null) return _fs;
            _fs = new DWSIM.DynamicRunner.Flowsheet(null, null);
            _fs.Init();
            return _fs;
        }

        // Devi, V. K. P. J.; Sai, P. S. T.; Balakrishnan, A. R. Heterogeneous azeotropic distillation for the separation of
        // n-propanol + water mixture using n-propyl acetate as entrainer. Fluid Phase Equilib. 2017, 447, 1-11,
        // doi:10.1016/j.fluid.2017.05.012, as the ThermoML archive of NIST TRC gives it. Binary 1-propanol + water at
        // 101 kPa: x1, y1 (1-propanol) and T (K). The pure compounds at x1 = 0 and 1 are left out.
        private static readonly double[,] DeviTxy =
        {
            { 0.0511, 0.2535, 365.4 }, { 0.0533, 0.2686, 365.1 }, { 0.078, 0.2972, 363.3 }, { 0.1127, 0.3237, 362.8 },
            { 0.2728, 0.3791, 361.7 }, { 0.3139, 0.3851, 361.4 }, { 0.3494, 0.3848, 361.2 }, { 0.3595, 0.3865, 361.0 },
            { 0.4054, 0.4, 360.9 }, { 0.4049, 0.4102, 360.7 }, { 0.566, 0.4548, 361.1 }, { 0.6645, 0.5366, 361.4 },
            { 0.8284, 0.6574, 363.8 }, { 0.8575, 0.7124, 364.8 },
        };

        // The azeotrope of the same article at 101 kPa: T = 360.8 K, x1 = 0.437.
        private static readonly double[,] DeviAzeotrope = { { 360.8, 101.0, 0.437 } };

        // Gupta, B. S.; Taha, M.; Lee, M.-J. A green process for recovery of 1-propanol/2-propanol from their aqueous
        // solutions: Experimental and MD simulation studies. J. Chem. Thermodyn. 2017, 105, 76-85,
        // doi:10.1016/j.jct.2016.10.001, from the ThermoML archive of NIST TRC. Binary 1-propanol + water at 101.3 kPa:
        // x1, y1 and T (K), without the pure compounds.
        private static readonly double[,] GuptaTxy =
        {
            { 0.011, 0.176, 368.3 }, { 0.029, 0.29, 365.1 }, { 0.04, 0.315, 363.9 }, { 0.034, 0.303, 364.3 },
            { 0.057, 0.358, 362.5 }, { 0.087, 0.385, 361.6 }, { 0.225, 0.401, 361.1 }, { 0.242, 0.403, 361.0 },
            { 0.261, 0.402, 361.0 }, { 0.312, 0.411, 361.0 }, { 0.313, 0.412, 361.0 }, { 0.354, 0.415, 360.9 },
            { 0.473, 0.438, 360.9 }, { 0.607, 0.483, 361.3 }, { 0.727, 0.553, 362.3 }, { 0.791, 0.607, 363.2 },
        };

        // Vrbka, P.; Fenclova, D.; Lastovka, V.; Dohnal, V. Measurement of infinite dilution activity coefficients of
        // 1-alkanols (C1-C5) in water as a function of temperature (273-373 K). Fluid Phase Equilib. 2005, 237, 123-129,
        // doi:10.1016/j.fluid.2005.08.018, from the ThermoML archive of NIST TRC. T (K) and the activity coefficient of
        // 1-propanol at infinite dilution in water.
        private static readonly double[,] VrbkaGammaInf =
        {
            { 273.35, 8.9 }, { 283.15, 11.2 }, { 293.15, 13.5 }, { 303.15, 15.3 }, { 308.15, 16.1 }, { 313.15, 16.7 },
            { 318.15, 17.5 }, { 323.15, 18.1 }, { 328.15, 18.6 }, { 333.15, 19.0 }, { 358.15, 20.1 }, { 363.15, 19.5 },
            { 368.15, 18.7 }, { 372.15, 18.9 },
        };

        private static void AddRow(RegressionCase c, double t, double p, double x1, double y1, double g1)
        {
            c.tp.Add(t); c.pp.Add(p); c.x1p.Add(x1); c.yp.Add(y1); c.x2p.Add(double.NaN);
            c.tl.Add(double.NaN); c.ts.Add(double.NaN); c.g1p.Add(g1); c.g2p.Add(double.NaN); c.checkp.Add(true);
        }

        private static RegressionCase Txy(double[,] data, double p)
        {
            var c = new RegressionCase { datatype = DataType.Txy, tunit = "K", punit = "kPa", comp1 = "1-propanol", comp2 = "Water", model = "NRTL" };
            for (int i = 0; i < data.GetLength(0); i++) AddRow(c, data[i, 2], p, data[i, 0], data[i, 1], double.NaN);
            return c;
        }

        private static RegressionCase GammaInf(double weight)
        {
            var c = new RegressionCase { datatype = DataType.GammaInf, tunit = "K", punit = "kPa", comp1 = "1-propanol", comp2 = "Water", model = "NRTL", weight = weight };
            for (int i = 0; i < VrbkaGammaInf.GetLength(0); i++) AddRow(c, VrbkaGammaInf[i, 0], double.NaN, double.NaN, double.NaN, VrbkaGammaInf[i, 1]);
            return c;
        }

        private static RegressionCase Azeotropes(double weight)
        {
            var c = new RegressionCase { datatype = DataType.Azeotrope, tunit = "K", punit = "kPa", comp1 = "1-propanol", comp2 = "Water", model = "NRTL", weight = weight };
            for (int i = 0; i < DeviAzeotrope.GetLength(0); i++) AddRow(c, DeviAzeotrope[i, 0], DeviAzeotrope[i, 1], DeviAzeotrope[i, 2], double.NaN, double.NaN);
            return c;
        }

        /// <summary>NRTL for 1-propanol + water with alpha12 fixed at 0.3, A12 and A21 free between -5000 and 5000 cal/mol.</summary>
        private static RegressionCase NrtlCase(RegressionCase main)
        {
            main.method = "IPOPT";
            main.objfunction = "Least Squares (min T/P+y/x)";
            main.idealvapormodel = true;
            main.iepar1 = 0; main.llim1 = -5000; main.ulim1 = 5000;
            main.iepar2 = 0; main.llim2 = -5000; main.ulim2 = 5000;
            main.iepar3 = 0.3; main.llim3 = 0.0; main.ulim3 = 0.8; main.fixed3 = true;
            main.maxits = 400;
            return main;
        }

        private static DeviationItem Dev(DataSetResult set, DeviationQuantity q) => set.Deviations.FirstOrDefault(d => d.Quantity == q);

        private static string Line(string name, RegressionResult r)
        {
            string F(double v, string fmt = "G5") => double.IsNaN(v) ? "-" : v.ToString(fmt, CultureInfo.InvariantCulture);
            var vle = r.Sets[0];
            var g = r.Sets.FirstOrDefault(s => s.DataType == DataType.GammaInf);
            var az = r.Sets.FirstOrDefault(s => s.DataType == DataType.Azeotrope);
            var t = Dev(vle, DeviationQuantity.Temperature);
            var y = Dev(vle, DeviationQuantity.VaporFraction);
            var gi = g == null ? null : Dev(g, DeviationQuantity.GammaInf1);
            var at = az == null ? null : Dev(az, DeviationQuantity.Temperature);
            var ay = az == null ? null : Dev(az, DeviationQuantity.VaporFraction);
            var pars = string.Join(" ", r.Parameters.Select(kv => kv.Key + "=" + F(kv.Value, "G6")));
            return string.Join(";", name, pars, F(r.Objective),
                F(t?.AAD ?? double.NaN), F(100 * (t?.AARD ?? double.NaN)), F(y?.AAD ?? double.NaN),
                F(100 * (gi?.AARD ?? double.NaN)), F(gi?.MaxAbs ?? double.NaN),
                F(at?.AAD ?? double.NaN), F(ay?.AAD ?? double.NaN), r.Evaluations.ToString(CultureInfo.InvariantCulture),
                string.Join(" ", r.Warnings.Select(w => w.Kind.ToString())), F(r.Elapsed.TotalSeconds, "F1"));
        }

        private static RegressionResult Run(RegressionCase c, int degree)
        {
            var study = new RegressionStudy(c, Flowsheet().AvailableCompounds) { TemperatureDependent = degree > 0, TemperatureDegree = Math.Max(1, degree) };
            using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(10));
            var r = study.Run(null, cts.Token);
            Assert.That(r.Succeeded, Is.True, r.ErrorMessage);
            return r;
        }

        /// <summary>
        /// Fits NRTL to the T-x-y data of Devi et al. alone (the activity coefficients and the azeotrope with weight 0, so
        /// that the model only predicts them), then together with the activity coefficients at infinite dilution of
        /// Vrbka et al. and the azeotrope, with constant parameters and with A + B T and A + B T + C T². The table goes
        /// to TestContext and, when REGRESSION_VALIDATION_DIR is set, to propanol-water-datasets.csv there.
        /// </summary>
        [Test]
        public void PropanolWaterVleGammaInfAndAzeotrope()
        {
            RegressionCase Build(double gammaWeight, double azeotropeWeight)
            {
                var c = NrtlCase(Txy(DeviTxy, 101.0));
                c.datasets.Add(GammaInf(gammaWeight));
                c.datasets.Add(Azeotropes(azeotropeWeight));
                return c;
            }

            var vleOnly = Run(Build(0, 0), 0);
            var together = Run(Build(1, 1), 0);
            var linear = Run(Build(1, 1), 1);
            var quadratic = Run(Build(1, 1), 2);

            var sb = new StringBuilder();
            sb.AppendLine("fit;parameters (cal/mol, T in K);objective;T AAD (K);T AARD (%);y1 AAD;gamma1inf AARD (%);gamma1inf max dev;azeotrope T dev (K);azeotrope y1-x1;evaluations;warnings;seconds");
            sb.AppendLine(Line("VLE only, constant", vleOnly));
            sb.AppendLine(Line("VLE + gammainf + azeotrope, constant", together));
            sb.AppendLine(Line("VLE + gammainf + azeotrope, A + B T", linear));
            sb.AppendLine(Line("VLE + gammainf + azeotrope, A + B T + C T2", quadratic));
            TestContext.Progress.WriteLine(sb.ToString());
            var dir = Environment.GetEnvironmentVariable("REGRESSION_VALIDATION_DIR");
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "propanol-water-datasets.csv"), sb.ToString());
            }

            double G(RegressionResult r) => Dev(r.Sets[1], DeviationQuantity.GammaInf1).AARD;
            double T(RegressionResult r) => Dev(r.Sets[0], DeviationQuantity.Temperature).AARD;
            Assert.That(vleOnly.Sets.Count, Is.EqualTo(3));
            Assert.That(vleOnly.Sets[1].Points.Count, Is.EqualTo(VrbkaGammaInf.GetLength(0)));
            // the activity coefficients that the fit sees come closer to the data than those it only predicts
            Assert.That(G(together), Is.LessThan(G(vleOnly)));
            // a temperature dependence follows the activity coefficients from 273 K to 372 K better
            Assert.That(G(linear), Is.LessThan(G(together)));
            Assert.That(linear.TemperatureFit, Is.Not.Null);
            Assert.That(linear.TemperatureFit.Direct, Is.True);
            Assert.That(linear.Parameters.Keys, Is.SupersetOf(new[] { "A12", "B12", "C12", "A21", "B21", "C21", "alpha12" }));
            Assert.That(linear.Parameters["C12"], Is.EqualTo(0.0));
            Assert.That(quadratic.Parameters["alpha12"], Is.EqualTo(0.3).Within(1e-12), "alpha12 stays fixed");
            // constant parameters can't follow the activity coefficients from 273 K to 372 K and the VLE at 361 K together,
            // so only the fits that leave the activity coefficients out or let the parameters depend on T keep the bubble
            // temperatures within 1 % of the data
            foreach (var r in new[] { vleOnly, linear, quadratic })
                Assert.That(T(r), Is.LessThan(0.01), "the bubble temperatures stay within 1 % of the data");
            // a parabola can't fit worse than the line it starts from
            Assert.That(quadratic.Objective, Is.LessThanOrEqualTo(linear.Objective * (1 + 1e-6)));
        }

        /// <summary>Two VLE tables of the same pair, fitted together, each with its own deviations.</summary>
        [Test]
        public void TwoVleTablesFitTogether()
        {
            var c = NrtlCase(Txy(DeviTxy, 101.0));
            var gupta = Txy(GuptaTxy, 101.3);
            c.datasets.Add(gupta);
            var r = Run(c, 0);
            TestContext.Progress.WriteLine(Line("Devi + Gupta, constant", r));
            Assert.That(r.Sets.Count, Is.EqualTo(2));
            Assert.That(r.Sets[1].Points.Count, Is.EqualTo(GuptaTxy.GetLength(0)));
            Assert.That(Dev(r.Sets[1], DeviationQuantity.Temperature), Is.Not.Null);
            Assert.That(Dev(r.Sets[1], DeviationQuantity.VaporFraction), Is.Not.Null);
        }

        /// <summary>A case with additional sets keeps them through a file, and the wizard opens and writes them unchanged.</summary>
        [Test]
        public void DataSetsSurviveTheFileAndTheWizard()
        {
            var c = NrtlCase(Txy(DeviTxy, 101.0));
            c.datasets.Add(GammaInf(2.5));
            c.datasets.Add(Azeotropes(1.0));
            c.tdependence = 1;
            var json = RegressionCaseFile.ToJson(c);
            var again = RegressionCaseFile.Read(new MemoryStream(Encoding.UTF8.GetBytes(json)));
            Assert.That(again.datasets.Count, Is.EqualTo(2));
            Assert.That(again.datasets[0].datatype, Is.EqualTo(DataType.GammaInf));
            Assert.That(again.datasets[0].weight, Is.EqualTo(2.5));
            Assert.That((double)again.datasets[0].g1p[3], Is.EqualTo(VrbkaGammaInf[3, 1]));
            Assert.That(again.tdependence, Is.EqualTo(1));

            var path = Path.Combine(Path.GetTempPath(), "dwsim-datasets-" + Guid.NewGuid().ToString("N") + ".dwrsd");
            try
            {
                RegressionCaseFile.Save(c, path);
                var fs = Flowsheet();
                var s = DataRegressionWizard.Create(fs.AvailableCompounds, fs, casePath: path);
                s.Wizard.Steps.First(st => st.Fields.Any(f => f.Id == DataRegressionWizard.DataId)).Entering();
                Assert.That(s.DataSetCount, Is.EqualTo(3));
                var w = s.ToCase();
                Assert.That(w.datasets.Count, Is.EqualTo(2));
                Assert.That(w.datasets.Select(d => d.datatype), Is.EqualTo(new[] { DataType.GammaInf, DataType.Azeotrope }));
                Assert.That(w.datasets[1].x1p.Count, Is.EqualTo(1));
                Assert.That((double)w.datasets[1].x1p[0], Is.EqualTo(0.437).Within(1e-12));
                Assert.That((double)w.datasets[1].pp[0], Is.EqualTo(101.0).Within(1e-9));
                for (int i = 0; i < VrbkaGammaInf.GetLength(0); i++)
                {
                    Assert.That((double)w.datasets[0].tp[i], Is.EqualTo(VrbkaGammaInf[i, 0]).Within(1e-9));
                    Assert.That((double)w.datasets[0].g1p[i], Is.EqualTo(VrbkaGammaInf[i, 1]).Within(1e-12));
                }
                Assert.That(w.tdependence, Is.EqualTo(1));
            }
            finally
            {
                File.Delete(path);
            }
        }

        /// <summary>The menu of the data step adds a set of the kind picked, and the table takes the columns of that kind.</summary>
        [Test]
        public void WizardAddsAndRemovesADataSet()
        {
            var fs = Flowsheet();
            var s = DataRegressionWizard.Create(fs.AvailableCompounds, fs);
            s.Wizard.Pick(DataRegressionWizard.Compound1Id).Value = "1-propanol";
            s.Wizard.Pick(DataRegressionWizard.Compound2Id).Value = "Water";
            s.Wizard.Steps.First(st => st.Fields.Any(f => f.Id == DataRegressionWizard.DataId)).Entering();
            var menu = (WizardActionField)s.Wizard.Field(DataRegressionWizard.DataSetActionsId);
            var add = menu.Actions.First(a => a.Title == DataRegressionWizard.DataTypeName(DataType.GammaInf));
            s.Wizard.RunActionAsync(add, new WizardActionContext { Cancellation = CancellationToken.None }).GetAwaiter().GetResult();
            Assert.That(s.DataSetCount, Is.EqualTo(2));
            Assert.That(s.TableDataType, Is.EqualTo(DataType.GammaInf));
            Assert.That(s.ImportText("T (K)\tg1\tg2\r\n298.15\t14.0\t\r\n"), Is.EqualTo(1));
            var c = s.ToCase();
            Assert.That(c.datasets.Count, Is.EqualTo(1));
            Assert.That((double)c.datasets[0].g1p[0], Is.EqualTo(14.0));
            Assert.That(double.IsNaN((double)c.datasets[0].g2p[0]), Is.True);

            var removeField = (WizardActionField)s.Wizard.Field(DataRegressionWizard.RemoveSetId);
            Assert.That(removeField.Visible(), Is.True);
            var remove = removeField.Actions.Single();
            s.Wizard.RunActionAsync(remove, new WizardActionContext { Cancellation = CancellationToken.None }).GetAwaiter().GetResult();
            Assert.That(s.DataSetCount, Is.EqualTo(1));
            Assert.That(s.ToCase().datasets.Count, Is.EqualTo(0));
            Assert.That(removeField.Visible(), Is.False);
        }
    }
}
