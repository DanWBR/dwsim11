//    Black oil fluids as stock-tank components: every fluid is its stock-tank oil, its stock-tank gas and its water,
//    and the flash dissolves the gas in the oil by the Standing solution gas. A phase is then made of the components
//    themselves, so what leaves a separator as gas, oil or water stays that when it is flashed again.

using System;
using System.Linq;
using DWSIM.GlobalSettings;
using DWSIM.Interfaces.Enums;
using DWSIM.Interfaces.Enums.GraphicObjects;
using DWSIM.Thermodynamics.Streams;
using BOB = DWSIM.Thermodynamics.Utilities.BlackOil.BlackOilCompoundBuilder;
using BOP = DWSIM.Thermodynamics.PropertyPackages.Auxiliary.BlackOilProperties;
using NUnit.Framework;

namespace DWSIM.Engine.SmokeTests
{
    [TestFixture]
    public class BlackOilComponentTests
    {
        static readonly (string Name, double Api, double Sgg, double Gor, double Bsw, double Sgw)[] Fluids =
        {
            ("Light", 39.5, 0.6868, 180.0, 5.0, 1.0),
            ("Watery", 42.0, 0.7159, 340.0, 84.0, 1.19),
        };

        const double T = 348.15, P = 60e5;

        DWSIM.DynamicRunner.Flowsheet fs;

        [OneTimeSetUp]
        public void Setup()
        {
            Settings.AutomationMode = true;
            Settings.InspectorEnabled = false;
            Settings.CultureInfo = "en";
            FlowsheetBase.FlowsheetBase.AddPropPacks();
            fs = new DWSIM.DynamicRunner.Flowsheet(null, null);
            fs.Init();
            foreach (var f in Fluids)
                foreach (var cp in BOB.BuildComponents(f.Name, BOB.SGOFromAPI(f.Api), f.Sgg, f.Gor, f.Bsw, f.Sgw, 0.0, 293.15, 0.0, 323.15, "test"))
                {
                    fs.AvailableCompounds[cp.Name] = cp;
                    fs.AddCompound(cp.Name);
                }
            // an oil with two points of dead oil viscosity, 20 and 8 cSt at 40 and 80 C
            foreach (var cp in BOB.BuildComponents("Pointed", BOB.SGOFromAPI(25.0), 0.7, 100.0, 0.0, 1.0, 20e-6, 313.15, 8e-6, 353.15, "test"))
            {
                fs.AvailableCompounds[cp.Name] = cp;
                fs.AddCompound(cp.Name);
            }
            fs.CreateAndAddPropertyPackage(fs.AvailablePropertyPackages.Keys.First(k => k.Contains("Black Oil")));
        }

        /// <summary>A stream of the fluid, by the stock-tank mass fractions of its components.</summary>
        MaterialStream Stream(string fluid, double t, double p, double w)
        {
            var f = Fluids.First(x => x.Name == fluid);
            var x = BOB.StockTankMassFractions(BOB.SGOFromAPI(f.Api), f.Sgg, f.Gor, f.Bsw, f.Sgw);
            var mass = fs.SelectedCompounds.Keys.Select(n => n == fluid + " oil" ? x[0] : n == fluid + " gas" ? x[1] : n == fluid + " water" ? x[2] : 0.0).ToArray();
            var mw = fs.SelectedCompounds.Values.Select(c => c.Molar_Weight).ToArray();
            var moles = mass.Select((m, i) => m / mw[i]).ToArray();
            double s = moles.Sum();
            return Stream(moles.Select(v => v / s).ToArray(), t, p, w);
        }

        MaterialStream Stream(double[] z, double t, double p, double w)
        {
            var o = fs.AddObject(ObjectType.MaterialStream, 0, 0, "S-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var ms = (MaterialStream)fs.SimulationObjects[o.Name];
            ((DWSIM.Interfaces.ISimulationObject)ms).PropertyPackage = fs.PropertyPackages.Values.First();
            ms.SetOverallComposition(z);
            ms.SetTemperature(t);
            ms.SetPressure(p);
            ms.SetMassFlow(w);
            ms.Calculate();
            return ms;
        }

        static double Mass(MaterialStream ms, string phase) => ms.GetPhase(phase).Properties.massflow.GetValueOrDefault();

        [Test]
        public void TheStockTankHoldsTheGasOfTheGorAndTheWaterOfTheWaterCut()
        {
            var bop = new BOP();
            foreach (var f in Fluids)
            {
                var ms = Stream(f.Name, bop.StockTankTemperature, bop.StockTankPressure, 1.0);
                var x = BOB.StockTankMassFractions(BOB.SGOFromAPI(f.Api), f.Sgg, f.Gor, f.Bsw, f.Sgw);
                Assert.That(Mass(ms, "Liquid2"), Is.EqualTo(x[2]).Within(1e-9), f.Name + ": water");
                // the oil keeps the little gas that Standing dissolves at the stock tank
                double dissolved = bop.SolutionGasStanding(bop.StockTankTemperature, bop.StockTankPressure, BOB.SGOFromAPI(f.Api), f.Sgg)
                                   * x[0] / bop.StockTankOilDensity(BOB.SGOFromAPI(f.Api)) * bop.StockTankGasDensity(f.Sgg);
                Assert.That(Mass(ms, "Vapor"), Is.EqualTo(x[1] - dissolved).Within(1e-9), f.Name + ": free gas");
                Assert.That(Mass(ms, "Vapor") + Mass(ms, "Liquid1") + Mass(ms, "Liquid2"), Is.EqualTo(1.0).Within(1e-9), f.Name + ": mass");
            }
        }

        [Test]
        public void AStreamGivesBackTheGorAndTheWaterCutOfItsFluid()
        {
            foreach (var f in Fluids)
            {
                var ms = Stream(f.Name, T, P, 1.0);
                var cprops = fs.SelectedCompounds.Values.Cast<DWSIM.Interfaces.ICompoundConstantProperties>().ToList();
                var v = BOB.StockTankVolumes(cprops, ms.GetOverallComposition());
                Assert.That(v[1] / v[0], Is.EqualTo(f.Gor).Within(1e-9).Percent, f.Name + ": GOR");
                Assert.That(v[2] / (v[0] + v[2]) * 100.0, Is.EqualTo(f.Bsw).Within(1e-9).Percent, f.Name + ": water cut");
            }
        }

        [Test]
        public void ASeparatedPhaseStaysThatPhase()
        {
            foreach (var f in Fluids)
            {
                var ms = Stream(f.Name, T, P, 1.0);
                Assert.That(Mass(ms, "Vapor"), Is.GreaterThan(0.0), f.Name + ": the fluid has free gas at the separator");
                foreach (var (label, name) in new[] { (PhaseLabel.Vapor, "Vapor"), (PhaseLabel.Liquid1, "Liquid1"), (PhaseLabel.Liquid2, "Liquid2") })
                {
                    var s = (MaterialStream)ms.CloneXML();
                    s.AssignFromPhase(label, ms, true);
                    s.SpecType = StreamSpec.Temperature_and_Pressure;
                    s.SetTemperature(T);
                    s.SetPressure(P);
                    s.Calculate();
                    Assert.That(s.GetPhase(name).Properties.massfraction.GetValueOrDefault(), Is.EqualTo(1.0).Within(1e-9),
                        f.Name + ": the " + name + " of the separator flashes back to all " + name);
                }
            }
        }

        [Test]
        public void EachComponentKeepsItsMassAcrossThePhases()
        {
            foreach (var f in Fluids)
            {
                var ms = Stream(f.Name, T, P, 1.0);
                foreach (var c in new[] { " oil", " gas", " water" })
                {
                    string name = f.Name + c;
                    double total = ms.GetPhase("Mixture").Compounds[name].MassFraction.GetValueOrDefault();
                    double sum = 0.0;
                    foreach (var phase in new[] { "Vapor", "Liquid1", "Liquid2" })
                        sum += Mass(ms, phase) * ms.GetPhase(phase).Compounds[name].MassFraction.GetValueOrDefault();
                    Assert.That(sum, Is.EqualTo(total).Within(1e-9), name + ": the phases hold the mass of the component");
                }
            }
        }

        [Test]
        public void AnOilWithViscosityPointsMixesWithOneWithout()
        {
            var light = Fluids[0];
            var xl = BOB.StockTankMassFractions(BOB.SGOFromAPI(light.Api), light.Sgg, light.Gor, light.Bsw, light.Sgw);
            var xp = BOB.StockTankMassFractions(BOB.SGOFromAPI(25.0), 0.7, 100.0, 0.0, 1.0);
            var mass = fs.SelectedCompounds.Keys.Select(n =>
                n == "Light oil" ? 0.995 * xl[0] : n == "Light gas" ? 0.995 * xl[1] : n == "Light water" ? 0.995 * xl[2] :
                n == "Pointed oil" ? 0.005 * xp[0] : n == "Pointed gas" ? 0.005 * xp[1] : n == "Pointed water" ? 0.005 * xp[2] : 0.0).ToArray();
            var mw = fs.SelectedCompounds.Values.Select(c => c.Molar_Weight).ToArray();
            var moles = mass.Select((m, i) => m / mw[i]).ToArray();
            double s = moles.Sum();
            var ms = Stream(moles.Select(v => v / s).ToArray(), T, P, 1.0);
            double mu = ms.GetPhase("Liquid1").Properties.viscosity.GetValueOrDefault();
            Assert.That(double.IsNaN(mu), Is.False, "the oil of the two fluids has a viscosity");
            Assert.That(mu, Is.GreaterThan(0.0));
        }

        [Test]
        public void LasaterSolutionGasFollowsItsCharts()
        {
            // Brill and Mukherjee (1999), Eq. B-7 with Figs. B-6 and B-7: a 30 API oil has a tank-oil molar weight of
            // about 336, and the mole fraction of gas at a bubble point pressure factor of 2.22 psia/R is about 0.5
            var bop = new BOP();
            double sgo = BOB.SGOFromAPI(30.0), sgg = 0.75, TR = 660.0, T = TR / 1.8;
            double p = 2.221 * TR / sgg / 0.000145038;
            double rs = bop.SolutionGasLasater(T, p, sgo, sgg) * BOP.ScfPerStb;
            double expected = 132755.0 * sgo / 335.6 * 0.5 / 0.5;
            Assert.That(rs, Is.EqualTo(expected).Within(1.0).Percent);
            Assert.That(bop.SolutionGasLasater(T, 0.5 * p, sgo, sgg), Is.LessThan(bop.SolutionGasLasater(T, p, sgo, sgg)));
        }

        [Test]
        public void AboveTheBubblePointAllTheGasIsInTheOil()
        {
            var ms = Stream("Light", T, 400e5, 1.0);
            Assert.That(Mass(ms, "Vapor"), Is.EqualTo(0.0).Within(1e-12));
            var x = BOB.StockTankMassFractions(BOB.SGOFromAPI(Fluids[0].Api), Fluids[0].Sgg, Fluids[0].Gor, Fluids[0].Bsw, Fluids[0].Sgw);
            Assert.That(Mass(ms, "Liquid1"), Is.EqualTo(x[0] + x[1]).Within(1e-9), "the oil holds its stock-tank oil and all of its gas");
        }

        [Test]
        public void TheOilHoldsTheStandingSolutionGas()
        {
            var bop = new BOP();
            var f = Fluids[0];
            double sgo = BOB.SGOFromAPI(f.Api);
            var ms = Stream(f.Name, T, P, 1.0);
            double rs = bop.SolutionGasStanding(T, P, sgo, f.Sgg);
            Assert.That(rs, Is.LessThan(f.Gor), "the separator is below the bubble point");
            var x = BOB.StockTankMassFractions(sgo, f.Sgg, f.Gor, f.Bsw, f.Sgw);
            double dissolved = x[1] - Mass(ms, "Vapor");
            double rsOil = dissolved / bop.StockTankGasDensity(f.Sgg) / (x[0] / bop.StockTankOilDensity(sgo));
            Assert.That(rsOil, Is.EqualTo(rs).Within(1e-9).Percent);
            // the density of the oil is its stock-tank oil and its gas over its formation volume
            Assert.That(ms.GetPhase("Liquid1").Properties.density.GetValueOrDefault(),
                Is.EqualTo((bop.StockTankOilDensity(sgo) + rs * bop.StockTankGasDensity(f.Sgg)) / bop.OilFormationVolumeFactor(T, P, sgo, f.Sgg, rs)).Within(1e-9).Percent);
        }

        [Test]
        public void TheWaterTakesItsGravity()
        {
            var ms = Stream("Watery", T, P, 1.0);
            var bop = new BOP();
            Assert.That(ms.GetPhase("Liquid2").Properties.density.GetValueOrDefault(), Is.EqualTo(bop.WaterDensity(T, 1.19)).Within(1e-9).Percent);
        }

        [Test]
        public void AMixtureFlashesBackToTheTemperatureOfItsStreams()
        {
            var a = Stream("Light", T, P, 1.0);
            var b = Stream("Watery", 320.0, P, 1.0);
            var mix = ((MaterialStream)a.CloneXML()).Add(b);
            double hSum = (a.GetMassEnthalpy() + b.GetMassEnthalpy()) / 2.0;
            Assert.That(mix.GetMassEnthalpy(), Is.EqualTo(hSum).Within(1e-9), "the mixer adds the enthalpies of the streams");

            var at = (MaterialStream)a.CloneXML();
            at.SpecType = StreamSpec.Pressure_and_Enthalpy;
            at.SetMassEnthalpy(a.GetMassEnthalpy());
            at.Calculate();
            Assert.That(at.GetTemperature(), Is.EqualTo(T).Within(0.01), "the pressure-enthalpy flash of a stream finds its temperature");

            var ph = (MaterialStream)mix.CloneXML();
            ph.SpecType = StreamSpec.Pressure_and_Enthalpy;
            ph.SetMassEnthalpy(hSum);
            ph.Calculate();
            Assert.That(ph.GetTemperature(), Is.GreaterThan(320.0).And.LessThan(T), "the mixture lands between its streams");
            Assert.That(Mass(ph, "Vapor") + Mass(ph, "Liquid1") + Mass(ph, "Liquid2"), Is.EqualTo(ph.GetMassFlow()).Within(1e-9));
        }
    }
}
