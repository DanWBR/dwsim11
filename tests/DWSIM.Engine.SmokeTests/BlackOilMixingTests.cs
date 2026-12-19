//    The Black Oil package with more than one black oil fluid. The flash splits every fluid by the mass fraction of its
//    free gas, so the phases take the molar weights of the fluids and their mass adds up to the mass of the stream; and
//    the enthalpy of a phase is the mass-weighted sum of the enthalpies of its fluids, so that a mixture of streams at
//    one temperature flashes back to that temperature. The two fluids are a low water cut oil and a high water cut oil.

using System;
using System.Linq;
using DWSIM.GlobalSettings;
using DWSIM.Interfaces.Enums;
using DWSIM.Interfaces.Enums.GraphicObjects;
using DWSIM.Thermodynamics.Streams;
using BOB = DWSIM.Thermodynamics.Utilities.BlackOil.BlackOilCompoundBuilder;
using NUnit.Framework;

namespace DWSIM.Engine.SmokeTests
{
    [TestFixture]
    public class BlackOilMixingTests
    {
        // name, API, gas specific gravity, GOR (sm3/sm3), water cut (%)
        static readonly (string Name, double Api, double Sgg, double Gor, double Bsw)[] Fluids =
        {
            ("Low water cut", 39.5, 0.6868, 1024.0, 5.0),
            ("High water cut", 42.0, 0.7159, 2089.0, 84.0),
        };

        const double T = 348.15, P = 189.793e5;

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
            {
                var cp = BOB.BuildConstantProperties(f.Name, BOB.SGOFromAPI(f.Api), f.Sgg, f.Gor, f.Bsw, 0.0, 293.15, 0.0, 323.15, "test");
                fs.AvailableCompounds[f.Name] = cp;
                fs.AddCompound(f.Name);
            }
            fs.CreateAndAddPropertyPackage(fs.AvailablePropertyPackages.Keys.First(k => k.Contains("Black Oil")));
        }

        MaterialStream Stream(string fluid, double t, double p, double w)
        {
            var o = fs.AddObject(ObjectType.MaterialStream, 0, 0, fluid + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            var ms = (MaterialStream)fs.SimulationObjects[o.Name];
            ((DWSIM.Interfaces.ISimulationObject)ms).PropertyPackage = fs.PropertyPackages.Values.First();
            ms.SetOverallComposition(fs.SelectedCompounds.Keys.Select(n => n == fluid ? 1.0 : 0.0).ToArray());
            ms.SetTemperature(t);
            ms.SetPressure(p);
            ms.SetMassFlow(w);
            ms.Calculate();
            return ms;
        }

        static double PhaseMass(MaterialStream ms, string phase) => ms.GetPhase(phase).Properties.massflow.GetValueOrDefault();

        [Test]
        public void ThePhasesAddUpToTheMassOfTheStream()
        {
            foreach (var f in Fluids)
            {
                var ms = Stream(f.Name, T, P, 1.0);
                Assert.That(PhaseMass(ms, "Vapor") + PhaseMass(ms, "OverallLiquid"), Is.EqualTo(1.0).Within(1e-9), f.Name);
            }
        }

        [Test]
        public void AtStockTankConditionsTheFreeGasIsTheGasOfTheGor()
        {
            // the stock-tank densities of the package: gas 1.22 SGG, oil 997 SGO and water 997 kg/m3
            foreach (var f in Fluids)
            {
                var ms = Stream(f.Name, (60.0 - 32.0) / 1.8 + 273.15, 14.7 * 6894.757293168, 1.0);
                double sgo = BOB.SGOFromAPI(f.Api), wor = f.Bsw / (100.0 - f.Bsw);
                double gas = f.Gor * f.Sgg * 1.22, oil = sgo * 997.0, water = 997.0 * wor;
                double expected = gas / (gas + oil + water);
                Assert.That(PhaseMass(ms, "Vapor") / ms.GetMassFlow(), Is.EqualTo(expected).Within(0.5).Percent, f.Name);
            }
        }

        [Test]
        public void TheWaterIsALiquidOfItsOwn()
        {
            // at stock-tank conditions the oil has given off its gas, and the water of the fluid is the second liquid:
            // the share of the water cut in the liquids, by mass
            foreach (var f in Fluids)
            {
                var ms = Stream(f.Name, (60.0 - 32.0) / 1.8 + 273.15, 14.7 * 6894.757293168, 1.0);
                double sgo = BOB.SGOFromAPI(f.Api), wor = f.Bsw / (100.0 - f.Bsw);
                double oil = sgo * 997.0, water = 997.0 * wor;
                double liquids = PhaseMass(ms, "Liquid1") + PhaseMass(ms, "Liquid2");
                Assert.That(PhaseMass(ms, "Liquid2") / liquids, Is.EqualTo(water / (oil + water)).Within(0.5).Percent, f.Name);
                Assert.That(ms.GetPhase("Liquid2").Properties.density.GetValueOrDefault(), Is.GreaterThan(ms.GetPhase("Liquid1").Properties.density.GetValueOrDefault()), f.Name + ": the water is denser than the oil");
                Assert.That(PhaseMass(ms, "OverallLiquid"), Is.EqualTo(liquids).Within(1e-9), f.Name + ": the overall liquid is the two liquids");
            }
        }

        [Test]
        public void AFluidWithoutWaterHasOneLiquid()
        {
            var cp = BOB.BuildConstantProperties("Dry oil", BOB.SGOFromAPI(30.0), 0.7, 100.0, 0.0, 0.0, 293.15, 0.0, 323.15, "test");
            fs.AvailableCompounds[cp.Name] = cp;
            if (!fs.SelectedCompounds.ContainsKey(cp.Name)) fs.AddCompound(cp.Name);
            var ms = Stream(cp.Name, T, P, 1.0);
            Assert.That(PhaseMass(ms, "Liquid2"), Is.EqualTo(0.0).Within(1e-12));
            Assert.That(PhaseMass(ms, "Liquid1") + PhaseMass(ms, "Vapor"), Is.EqualTo(1.0).Within(1e-9));
        }

        [Test]
        public void AMixtureFlashesBackToTheTemperatureOfItsStreams()
        {
            var a = Stream(Fluids[0].Name, T, P, 1.0);
            var b = Stream(Fluids[1].Name, T, P, 1.0);
            var mix = ((MaterialStream)a.CloneXML()).Add(b);
            double hSum = (a.GetMassEnthalpy() + b.GetMassEnthalpy()) / 2.0;
            Assert.That(mix.GetMassEnthalpy(), Is.EqualTo(hSum).Within(1e-9), "the mixer adds the enthalpies of the streams");

            var pt = (MaterialStream)mix.CloneXML();
            pt.SpecType = StreamSpec.Temperature_and_Pressure;
            pt.SetTemperature(T);
            pt.Calculate();
            Assert.That(pt.GetMassEnthalpy(), Is.EqualTo(hSum).Within(1e-6).Percent, "the enthalpy of the mixture is the sum of the enthalpies of its fluids");

            var ph = (MaterialStream)mix.CloneXML();
            ph.SpecType = StreamSpec.Pressure_and_Enthalpy;
            ph.SetMassEnthalpy(hSum);
            ph.Calculate();
            Assert.That(ph.GetTemperature(), Is.EqualTo(T).Within(0.01), "the pressure-enthalpy flash of the mixture");
        }
    }
}
