//    Vessel depressurization study: the engine behind the Depressurization utility.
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
using System.Linq;
using DWSIM.Automation.DynamicRunner.Depressurization;
using DWSIM.GlobalSettings;
using DWSIM.Interfaces.Enums.GraphicObjects;
using DWSIM.Thermodynamics.Streams;
using NUnit.Framework;

namespace DWSIM.Engine.SmokeTests
{
    [TestFixture]
    public class DepressurizationStudyTests
    {
        private DWSIM.DynamicRunner.Flowsheet _host = null!;
        private MaterialStream _source = null!;

        [OneTimeSetUp]
        public void Setup()
        {
            Settings.AutomationMode = true;
            Settings.InspectorEnabled = false;
            Settings.CultureInfo = "en";
            FlowsheetBase.FlowsheetBase.AddPropPacks();

            // the host flowsheet only lends its compounds, property package and a stream's composition
            _host = new DWSIM.DynamicRunner.Flowsheet(null, null);
            _host.Init();
            _host.AddCompound("Methane");
            _host.AddCompound("Ethane");
            _host.AddCompound("N-octane");
            var pp = new DWSIM.Thermodynamics.PropertyPackages.PengRobinsonPropertyPackage { Flowsheet = _host };
            _host.AddPropertyPackage(pp);
            var o = _host.AddObject(ObjectType.MaterialStream, 0, 0, "Feed gas");
            _source = (MaterialStream)_host.SimulationObjects[o.Name];
            _source.SetFlowsheet(_host);
            _source.SetPropertyPackage(pp);
            _source.SetOverallComposition(new[] { 0.6, 0.1, 0.3 });
            _source.SetTemperature(300.0);
            _source.SetPressure(40e5);
            _source.SetMassFlow(1.0);
            _source.Calculate();
        }

        private DepressurizationInput Input() => new DepressurizationInput
        {
            SourceStreamName = _source.Name,
            InitialPressure = 40e5,
            InitialTemperature = 300.0,
            InitialLiquidVolumeFraction = 0.3,
            Diameter = 1.5,
            Length = 6.0,
            OrificeDiameter = 0.025,
            DischargeCoefficient = 0.62,
            BackPressure = 2e5,
            TimeStep = 2.0,
            Duration = 600.0
        };

        [Test]
        public void AnAdiabaticBlowdownCoolsAndDepressurizesTheVessel()
        {
            var input = Input();
            input.StopAtPressure = 7e5;
            var r = DepressurizationStudy.Run(_host, input);

            TestContext.WriteLine($"{r.Points.Count} points in {r.Elapsed.TotalSeconds:F1} s; V {r.VesselVolume:F2} m3, wetted {r.WettedAreaAtStart:F2} m2, m0 {r.InitialMass:F0} kg");
            TestContext.WriteLine($"final P {r.FinalPressure / 1e5:F2} bar at {r.Points.Last().Time:F0} s; T min {r.MinimumFluidTemperature:F1} K, wall min wet {r.MinimumWettedWallTemperature:F1} dry {r.MinimumDryWallTemperature:F1}; peak {r.PeakMassFlow:F2} kg/s, released {r.TotalMassReleased:F0} kg; t50 {r.TimeToHalfPressure}; tstop {r.TimeToStopPressure}");
            foreach (var w in r.Warnings) TestContext.WriteLine("warning: " + w);

            Assert.That(r.Warnings.Where(w => w.StartsWith("The integration stopped")), Is.Empty);
            Assert.That(r.VesselVolume, Is.EqualTo(Math.PI / 4 * 1.5 * 1.5 * 6 + 2 * Math.PI * Math.Pow(1.5, 3) / 24).Within(1e-6), "cylinder plus two 2:1 heads");
            Assert.That(r.Points.First().Pressure, Is.EqualTo(40e5).Within(0.02 * 40e5));
            Assert.That(r.TimeToStopPressure, Is.Not.Null, "7 bar reached");
            Assert.That(r.FinalPressure, Is.LessThanOrEqualTo(7e5 + 1e4));
            Assert.That(r.TimeToHalfPressure, Is.LessThan(r.TimeToStopPressure));

            // pressure falls monotonically and the content cools on expansion
            for (int i = 1; i < r.Points.Count; i++)
                Assert.That(r.Points[i].Pressure, Is.LessThanOrEqualTo(r.Points[i - 1].Pressure + 1e3), $"t = {r.Points[i].Time}");
            Assert.That(r.MinimumFluidTemperature, Is.LessThan(300.0 - 5.0), "K");
            Assert.That(r.MinimumDryWallTemperature, Is.GreaterThan(r.MinimumFluidTemperature), "the metal lags the gas");
            Assert.That(r.PeakMassFlow, Is.GreaterThan(0.0));
            Assert.That(r.TotalMassReleased, Is.GreaterThan(0.0).And.LessThan(r.InitialMass));
            Assert.That(r.Points.Last().CumulativeMass, Is.EqualTo(r.TotalMassReleased).Within(1e-9));
        }

        [Test]
        public void TheFireCaseRaisesThePressureBeforeTheValveCanCatchUp()
        {
            var input = Input();
            input.Mode = DepressurizationMode.Fire;
            input.OrificeDiameter = 0.004;      // a small orifice: the fire wins at first
            input.FireDryWallHeatFlux = 20000.0;
            input.Duration = 120.0;
            var r = DepressurizationStudy.Run(_host, input);

            TestContext.WriteLine($"fire: P {r.Points.First().Pressure / 1e5:F2} -> {r.FinalPressure / 1e5:F2} bar, T {r.Points.First().Temperature:F1} -> {r.FinalTemperature:F1} K, dry wall max {r.MaximumDryWallTemperature:F1} K, fire heat {r.Points.Last().FireHeat:F0} kW");
            Assert.That(r.Points.Last().FireHeat, Is.GreaterThan(100.0), "kW of pool-fire heat on the wetted wall");
            Assert.That(r.FinalTemperature, Is.GreaterThan(300.0));
            Assert.That(r.MaximumDryWallTemperature, Is.GreaterThan(r.FinalTemperature + 20.0), "the unwetted metal heats up faster than the content");
        }

        [Test]
        public void TheIsothermalModeKeepsTheTemperature()
        {
            var input = Input();
            input.Mode = DepressurizationMode.Isothermal;
            input.Duration = 120.0;
            var r = DepressurizationStudy.Run(_host, input);
            Assert.That(r.FinalPressure, Is.LessThan(40e5));
            Assert.That(r.MinimumFluidTemperature, Is.EqualTo(300.0).Within(1.5));
            Assert.That(r.Warnings.Any(w => w.Contains("Isothermal")), Is.True);
        }

        [Test]
        public void AValveThatOpensSlowlyStartsClosed()
        {
            var input = Input();
            input.ValveOpeningTime = 30.0;
            input.Duration = 40.0;
            var r = DepressurizationStudy.Run(_host, input);
            var at10 = r.Points.First(p => p.Time >= 10.0);
            var at40 = r.Points.Last();
            Assert.That(at10.ValveOpening, Is.EqualTo(100.0 * 10.0 / 30.0).Within(1e-6));
            Assert.That(at40.ValveOpening, Is.EqualTo(100.0).Within(1e-9));
            Assert.That(at10.MassFlow, Is.LessThan(at40.MassFlow), "the flow grows as the valve opens");
        }

        [Test]
        public void AGasFilledVesselIsAcceptedWithAWarning()
        {
            var input = Input();
            input.InitialTemperature = 650.0;   // above the critical temperature of n-octane: all vapour
            input.Duration = 60.0;
            var r = DepressurizationStudy.Run(_host, input);
            Assert.That(r.Warnings.Any(w => w.Contains("all vapor")), Is.True);
            Assert.That(r.WettedAreaAtStart, Is.EqualTo(0.0));
            Assert.That(r.FinalPressure, Is.LessThan(40e5));
        }
        [Test]
        public void TheAnnexAFireHeatsTheWallAndTheFireproofingSlowsIt()
        {
            // the surface average of a large jet fire (API 521, Table A.5) on the whole wall, the BDV opening after 60 s
            DepressurizationInput Fire(double pfp)
            {
                var input = Input();
                input.Mode = DepressurizationMode.AnnexAFire;
                input.FireFlameEmissivity = 0.33; input.FireConvectiveCoefficient = 40.0;
                input.FireGasTemperature = 1173.0; input.FireFlameTemperature = 1373.0;
                input.ValveOpeningDelay = 60.0;
                input.Duration = 300.0;
                input.FireproofingThickness = pfp;
                input.FireproofingConductivity = 0.12; input.FireproofingDensity = 600.0; input.FireproofingSpecificHeat = 1000.0;
                return input;
            }
            var bare = DepressurizationStudy.Run(_host, Fire(0.0));
            var coated = DepressurizationStudy.Run(_host, Fire(0.010));
            TestContext.WriteLine($"bare: wall max {bare.MaximumDryWallTemperature - 273.15:F0} C, P max {bare.Points.Max(p => p.Pressure) / 1e5:F1} bar, fire {bare.Points[1].FireHeat:F0} kW at the start");
            TestContext.WriteLine($"10 mm: wall max {coated.MaximumDryWallTemperature - 273.15:F0} C, P max {coated.Points.Max(p => p.Pressure) / 1e5:F1} bar, fire {coated.Points[1].FireHeat:F0} kW at the start");
            Assert.That(bare.Warnings.Where(w => w.StartsWith("The integration stopped")), Is.Empty);
            Assert.That(coated.Warnings.Where(w => w.StartsWith("The integration stopped")), Is.Empty);
            // the valve stays closed through its delay, so the fire raises the pressure first
            var atDelay = bare.Points.First(p => p.Time >= 58.0);
            Assert.That(atDelay.ValveOpening, Is.EqualTo(0.0));
            Assert.That(atDelay.Pressure, Is.GreaterThan(40e5));
            Assert.That(bare.Points.Last().ValveOpening, Is.EqualTo(100.0));
            Assert.That(bare.MaximumDryWallTemperature, Is.GreaterThan(300.0 + 100.0), "the dry wall heats up in the fire");
            Assert.That(coated.MaximumDryWallTemperature, Is.LessThan(bare.MaximumDryWallTemperature - 50.0), "the fireproofing slows the steel");
            Assert.That(coated.Points.Max(p => p.Pressure), Is.LessThan(bare.Points.Max(p => p.Pressure)), "and the heat to the content");
        }

        [Test]
        public void ALeakDrainsTheLiquidAndThenTheGas()
        {
            var input = Input();
            input.NoBlowdownValve = true;
            input.LeakDiameter = 0.025;
            input.LeakElevation = 0.0;
            input.Duration = 900.0;
            var r = DepressurizationStudy.Run(_host, input);
            var first = r.Points[1];
            TestContext.WriteLine($"leak {first.LeakMassFlow:F1} kg/s at the start, {r.TotalLeakMass:F0} kg of {r.InitialMass:F0} kg; through the valve {r.TotalMassReleased:F1} kg; final P {r.FinalPressure / 1e5:F2} bar");
            Assert.That(r.Warnings.Where(w => w.StartsWith("The integration stopped")), Is.Empty);
            Assert.That(r.TotalMassReleased, Is.EqualTo(0.0).Within(1e-6), "the vessel doesn't have a valve");
            Assert.That(first.LeakMassFlow, Is.GreaterThan(1.0), "liquid through a 25 mm hole at 40 bar");
            Assert.That(r.TotalLeakMass, Is.GreaterThan(0.5 * r.InitialMass));
            Assert.That(r.Points.Last().Inventory, Is.EqualTo(r.InitialMass - r.TotalLeakMass).Within(0.03 * r.InitialMass), "the mass balance closes");
        }

        [Test]
        public void TheReliefValveHoldsAClosedVesselInTheFire()
        {
            // a closed vessel in the surface average of a pool fire (API 521, Table A.3): only the relief valve lets the vapor out
            var input = Input();
            input.Mode = DepressurizationMode.AnnexAFire;
            input.NoBlowdownValve = true;
            input.ReliefSetPressure = 45e5;
            input.ReliefOrificeDiameter = 0.05;
            input.Duration = 1800.0;
            input.TimeStep = 5.0;
            var r = DepressurizationStudy.Run(_host, input);
            double pmax = r.Points.Max(p => p.Pressure);
            TestContext.WriteLine($"P max {pmax / 1e5:F1} bar, relief {r.TotalReliefMass:F0} kg, final P {r.FinalPressure / 1e5:F1} bar, vapor {r.Points.Last().VaporInventory:F0} of {r.Points.Last().Inventory:F0} kg");
            Assert.That(r.Warnings.Where(w => w.StartsWith("The integration stopped")), Is.Empty);
            Assert.That(pmax, Is.GreaterThan(45e5), "the fire lifts the valve");
            Assert.That(pmax, Is.LessThan(1.12 * 45e5), "and the valve holds the pressure near its set point");
            Assert.That(r.TotalReliefMass, Is.GreaterThan(0.0));
            Assert.That(r.Points.Last().VaporInventory, Is.GreaterThan(0.0).And.LessThanOrEqualTo(r.Points.Last().Inventory));
        }

        [Test]
        public void ASphereTakesTheVolumeAndTheWettedAreaOfASphere()
        {
            var input = Input();
            input.Sphere = true;
            input.Diameter = 4.0;
            input.InitialLiquidVolumeFraction = 0.5;
            input.Duration = 60.0;
            var r = DepressurizationStudy.Run(_host, input);
            TestContext.WriteLine($"V {r.VesselVolume:F2} m3, wetted {r.WettedAreaAtStart:F2} m2");
            Assert.That(r.VesselVolume, Is.EqualTo(Math.PI * 64.0 / 6.0).Within(1e-6), "pi D^3 / 6");
            // half full: the liquid stands at the equator and wets half the outer area, pi DE^2 / 2
            double de = 4.0 + input.WallThickness;
            Assert.That(r.WettedAreaAtStart, Is.EqualTo(Math.PI * de * de / 2.0).Within(0.01));
        }

        [Test]
        public void ACaseRoundTripsThroughItsFile()
        {
            var input = new DepressurizationInput
            {
                SourceStreamName = "S-1", InitialPressure = 6270e3, InitialTemperature = 256.15, InitialLiquidVolumeFraction = 0.35,
                Horizontal = true, Diameter = 1.524, Length = 6.096, HeadType = "Hemispherical", WallThickness = 0.025, WallMaterial = "Stainless Steel",
                OutletNozzleElevation = 0.8, OutletHomogeneous = true, OrificeDiameter = 0.0254, DischargeCoefficient = 0.62, FlowCoefficientCv = 0.0,
                BackPressure = 1.5e5, ValveOpeningTime = 5.0, Mode = DepressurizationMode.Fire, AmbientTemperature = 303.15,
                IncludeWallHeatTransfer = false, InternalHeatTransferFactor = 0.7, FireEnvironmentFactor = 0.3, FireAdequateDrainage = false,
                FireDryWallHeatFlux = 20000.0, VesselBottomElevation = 1.2, TimeStep = 0.25, Duration = 900.0, StopAtPressure = 6.9e5,
                Sphere = false, ValveOpeningDelay = 30.0, NoBlowdownValve = false, LeakDiameter = 0.05, LeakDischargeCoefficient = 0.6, LeakElevation = 0.3,
                LeakBackPressure = 1.1e5, FireFlameEmissivity = 0.33, FireConvectiveCoefficient = 40.0, FireGasTemperature = 1173.0, FireFlameTemperature = 1373.0,
                FireSurfaceEmissivity = 0.7, FireExposedFraction = 0.4, FireproofingThickness = 0.012, FireproofingConductivity = 0.12, FireproofingDensity = 600.0,
                FireproofingSpecificHeat = 1100.0
            };
            var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "case-" + Guid.NewGuid().ToString("N") + DepressurizationInput.FileExtension);
            try
            {
                input.SaveToFile(path);
                var back = DepressurizationInput.LoadFromFile(path);
                foreach (var f in typeof(DepressurizationInput).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                    Assert.That(f.GetValue(back), Is.EqualTo(f.GetValue(input)), f.Name);
                var copy = new DepressurizationInput();
                copy.CopyFrom(back);
                Assert.That(copy.Mode, Is.EqualTo(DepressurizationMode.Fire));
                Assert.That(copy.StopAtPressure, Is.EqualTo(6.9e5));
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }
    }
}
