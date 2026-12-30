//    The pressurized storage sphere.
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
using DWSIM.GlobalSettings;
using DWSIM.Interfaces.Enums;
using DWSIM.Interfaces.Enums.GraphicObjects;
using DWSIM.Thermodynamics.Streams;
using DWSIM.UnitOperations.UnitOperations;
using NUnit.Framework;

namespace DWSIM.Engine.SmokeTests
{
    /// <summary>
    /// A storage sphere holds its inlet at saturation, filled to its level: the liquid takes the fill fraction of the
    /// volume, the masses are the densities times the volumes, the pressure is the vapor pressure of the content and
    /// the liquid leaves at the bottom with the head of the liquid above it.
    /// </summary>
    [TestFixture]
    public class StorageSphereTests
    {
        [OneTimeSetUp]
        public void Setup()
        {
            Settings.AutomationMode = true;
            Settings.InspectorEnabled = false;
            Settings.CultureInfo = "en";
            FlowsheetBase.FlowsheetBase.AddPropPacks();
        }

        static (DWSIM.DynamicRunner.Flowsheet fs, MaterialStream feed, StorageSphere sphere, MaterialStream liquid, MaterialStream vapor) Build(string[] compounds, double[] z)
        {
            var fs = new DWSIM.DynamicRunner.Flowsheet(null, null);
            fs.Init();
            foreach (var c in compounds) fs.AddCompound(c);
            var pp = new DWSIM.Thermodynamics.PropertyPackages.PengRobinsonPropertyPackage { Flowsheet = fs };
            fs.AddPropertyPackage(pp);
            MaterialStream Stream(string tag)
            {
                var ms = (MaterialStream)fs.SimulationObjects[fs.AddObject(ObjectType.MaterialStream, 0, 0, tag).Name];
                ms.SetFlowsheet(fs);
                ms.SetPropertyPackage(pp);
                return ms;
            }
            var feed = Stream("FEED");
            var vapor = Stream("VAPOR");
            var liquid = Stream("LIQUID");
            var sphere = (StorageSphere)fs.SimulationObjects[fs.AddObject(ObjectType.StorageSphere, 0, 0, "TK-1").Name];
            sphere.SetFlowsheet(fs);
            sphere.PropertyPackage = pp;
            fs.ConnectObjects(feed.GraphicObject, sphere.GraphicObject, 0, 0);
            fs.ConnectObjects(sphere.GraphicObject, vapor.GraphicObject, 0, 0);
            fs.ConnectObjects(sphere.GraphicObject, liquid.GraphicObject, 1, 0);
            feed.SetTemperature(298.15);
            feed.SetPressure(15e5);
            feed.SetMassFlow(10.0);
            feed.SetOverallComposition(z);
            return (fs, feed, sphere, liquid, vapor);
        }

        [Test]
        public void APureLiquidStandsAtItsVaporPressure()
        {
            var (fs, feed, sphere, liquid, _) = Build(new[] { "Propane" }, new[] { 1.0 });
            sphere.SphereDiameter = 12.0;
            sphere.FillFraction = 0.8;
            Assert.That(fs.SolveFlowsheet2(), Is.Empty);

            // the bubble pressure of the same package at the storage temperature
            var bubble = (MaterialStream)feed.CloneXML();
            bubble.SetFlowsheet(fs);
            bubble.SetPropertyPackage(sphere.PropertyPackage);
            bubble.PropertyPackage.CurrentMaterialStream = bubble;
            bubble.SetTemperature(298.15);
            bubble.SpecType = StreamSpec.Temperature_and_VaporFraction;
            bubble.Phases[2].Properties.molarfraction = 0.0;
            bubble.Calculate();
            var pv = bubble.GetPressure();

            TestContext.Out.WriteLine($"propane at 25 C: sphere {sphere.ContentPressure / 1e5:F4} bar, bubble {pv / 1e5:F4} bar; liquid {sphere.StoredLiquidMass:F0} kg, vapor {sphere.StoredVaporMass:F0} kg");
            Assert.That(sphere.ContentPressure, Is.EqualTo(pv).Within(1e-3 * pv), "a pure compound stands at its vapor pressure whatever the level");
            Check(sphere);
            Assert.That(liquid.GetMassFlow(), Is.EqualTo(10.0).Within(1e-6), "the inlet leaves as liquid");
            Assert.That(liquid.GetPressure(), Is.EqualTo(sphere.BottomPressure).Within(1e-6));
        }

        [TestCase(0.2)]
        [TestCase(0.5)]
        [TestCase(0.85)]
        public void AMixtureFillsTheSphereToItsLevel(double fill)
        {
            var (fs, _, sphere, liquid, vapor) = Build(new[] { "Propane", "N-butane" }, new[] { 0.6, 0.4 });
            sphere.SphereDiameter = 15.0;
            sphere.FillFraction = fill;
            sphere.TemperatureFromInlet = false;
            sphere.StorageTemperature = 303.15;
            sphere.VaporOutletFlow = 0.2;
            Assert.That(fs.SolveFlowsheet2(), Is.Empty);
            TestContext.Out.WriteLine($"fill {fill}: {sphere.ContentPressure / 1e5:F3} bar, vapor fraction {sphere.ContentVaporFraction:G4}, liquid {sphere.StoredLiquidMass:F0} kg, vapor {sphere.StoredVaporMass:F0} kg, h {sphere.LiquidHeight:F2} m, wetted {sphere.WettedArea:F1} m2, bottom {sphere.BottomPressure / 1e5:F3} bar, duty {sphere.DeltaQ:F1} kW");
            Check(sphere);
            Assert.That(sphere.ContentTemperature, Is.EqualTo(303.15).Within(1e-9));
            Assert.That(vapor.GetMassFlow(), Is.EqualTo(0.2).Within(1e-9), "the vapor draw");
            Assert.That(liquid.GetMassFlow() + vapor.GetMassFlow(), Is.EqualTo(10.0).Within(1e-6), "what comes in goes out");
            Assert.That(vapor.GetPressure(), Is.EqualTo(sphere.ContentPressure).Within(1e-6));
        }

        [Test]
        public void TheLimitsWarn()
        {
            var (fs, _, sphere, _, _) = Build(new[] { "Propane" }, new[] { 1.0 });
            sphere.FillFraction = 0.9;
            sphere.MaximumFillFraction = 0.85;
            sphere.ReliefSetPressure = 5e5;
            Assert.That(fs.SolveFlowsheet2(), Is.Empty);
            Assert.That(sphere.ContentPressure, Is.GreaterThan(sphere.ReliefSetPressure), "propane at 25 C is above 5 bar");
        }

        static void Check(StorageSphere s)
        {
            var volume = Math.PI * Math.Pow(s.SphereDiameter, 3) / 6;
            Assert.That(s.SphereVolume, Is.EqualTo(volume).Within(1e-9 * volume));
            Assert.That(s.StoredLiquidVolume + s.StoredVaporVolume, Is.EqualTo(volume).Within(1e-6 * volume), "the content fills the sphere");
            Assert.That(s.StoredLiquidVolume / volume, Is.EqualTo(s.FillFraction).Within(1e-5), "the liquid takes the fill fraction");
            Assert.That(s.StoredLiquidMass, Is.EqualTo(s.StoredLiquidDensity * s.StoredLiquidVolume).Within(1e-4 * s.StoredLiquidMass));
            Assert.That(s.StoredVaporMass, Is.EqualTo(s.StoredVaporDensity * s.StoredVaporVolume).Within(1e-4 * s.StoredVaporMass));
            Assert.That(StorageSphere.CapVolume(s.SphereDiameter, s.LiquidHeight), Is.EqualTo(s.StoredLiquidVolume).Within(1e-6 * volume), "the liquid height holds the liquid");
            Assert.That(s.WettedArea, Is.EqualTo(Math.PI * s.SphereDiameter * s.LiquidHeight).Within(1e-9));
            Assert.That(s.BottomPressure, Is.EqualTo(s.ContentPressure + s.StoredLiquidDensity * 9.80665 * s.LiquidHeight).Within(1e-6 * s.BottomPressure));
        }
    }
}
