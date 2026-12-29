//    A pipe and a valve between small gas vessels in dynamic mode.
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
using System.Linq;
using DWSIM.Automation.DynamicRunner;
using DWSIM.GlobalSettings;
using DWSIM.Interfaces.Enums.GraphicObjects;
using DWSIM.Thermodynamics.Streams;
using DWSIM.UnitOperations.UnitOperations;
using DWSIM.UnitOperations.UnitOperations.Auxiliary.Pipe;
using NUnit.Framework;
using DynamicsSpecType = DWSIM.Interfaces.Enums.Dynamics.DynamicsSpecType;

namespace DWSIM.Engine.SmokeTests
{
    /// <summary>
    /// Gas at 1000 kg/h into a 1 m3 vessel, through 193 m of 8" pipe to a second 1 m3 vessel, and out through a wide valve
    /// to the atmosphere. The pipe holds several times what each vessel holds and the valve passes the flow with a few
    /// hundred pascals, so a block that took its flow at the vessel pressure of the start of the step drew more than the
    /// vessel held: the vessels swung between full and empty and the pipe passed nothing on most steps. A pipe and a
    /// valve next to a vessel now take their flow at the pressure the vessel ends the step with.
    /// </summary>
    [TestFixture]
    public class DynamicsVesselCouplingTests
    {
        [OneTimeSetUp]
        public void Setup()
        {
            Settings.AutomationMode = true;
            Settings.InspectorEnabled = false;
            Settings.CultureInfo = "en";
            FlowsheetBase.FlowsheetBase.AddPropPacks();
        }

        [TestCase(0.5)]
        [TestCase(1.0)]
        public void APipeAndAValveBetweenSmallGasVesselsCarryTheFeed(double step)
        {
            var fs = new DWSIM.DynamicRunner.Flowsheet(null, null);
            fs.Init();
            fs.AddCompound("Nitrogen");
            var pp = new DWSIM.Thermodynamics.PropertyPackages.PengRobinsonPropertyPackage { Flowsheet = fs };
            fs.AddPropertyPackage(pp);

            MaterialStream Stream(string tag, DynamicsSpecType spec)
            {
                var ms = (MaterialStream)fs.SimulationObjects[fs.AddObject(ObjectType.MaterialStream, 0, 0, tag).Name];
                ms.SetFlowsheet(fs);
                ms.SetPropertyPackage(pp);
                ms.DynamicsSpec = spec;
                return ms;
            }
            Vessel Drum(string tag, MaterialStream inlet, MaterialStream gas, MaterialStream liquid)
            {
                var v = (Vessel)fs.SimulationObjects[fs.AddObject(ObjectType.Vessel, 0, 0, tag).Name];
                v.SetFlowsheet(fs);
                v.PropertyPackage = pp;
                fs.ConnectObjects(inlet.GraphicObject, v.GraphicObject, 0, 0);
                fs.ConnectObjects(v.GraphicObject, gas.GraphicObject, 0, 0);
                fs.ConnectObjects(v.GraphicObject, liquid.GraphicObject, 1, 0);
                return v;
            }

            var feed = Stream("FEED", DynamicsSpecType.Flow);
            var a = Stream("A", DynamicsSpecType.Pressure);
            var b = Stream("B", DynamicsSpecType.Pressure);
            var c = Stream("C", DynamicsSpecType.Pressure);
            var product = Stream("PRODUCT", DynamicsSpecType.Pressure);
            var v1 = Drum("V-1", feed, a, Stream("L1", DynamicsSpecType.Flow));

            var pipe = (Pipe)fs.SimulationObjects[fs.AddObject(ObjectType.Pipe, 0, 0, "LINE").Name];
            pipe.SetFlowsheet(fs);
            pipe.PropertyPackage = pp;
            pipe.Profile.Sections.Clear();
            pipe.Profile.Sections.Add(1, new PipeSection
            { Indice = 1, TipoSegmento = "Straight Tube", Quantidade = 1, Incrementos = 5, Material = "CarbonSteel", Comprimento = 193.0, Elevacao = 0.0, DE = 8.625, DI = 7.625 });
            pipe.Profile.Status = PipeEditorStatus.OK;
            pipe.ThermalProfile.TipoPerfil = ThermalEditorDefinitions.ThermalProfileType.Definir_CGTC;
            pipe.ThermalProfile.CGTC_Definido = 0.0;
            pipe.CreateDynamicProperties();
            fs.ConnectObjects(a.GraphicObject, pipe.GraphicObject, 0, 0);
            fs.ConnectObjects(pipe.GraphicObject, b.GraphicObject, 0, 0);

            var v2 = Drum("V-2", b, c, Stream("L2", DynamicsSpecType.Flow));
            var valve = (Valve)fs.SimulationObjects[fs.AddObject(ObjectType.Valve, 0, 0, "DAMPER").Name];
            valve.SetFlowsheet(fs);
            valve.PropertyPackage = pp;
            valve.CalcMode = Valve.CalculationMode.DeltaP;
            valve.DeltaP = 300.0;
            fs.ConnectObjects(c.GraphicObject, valve.GraphicObject, 0, 0);
            fs.ConnectObjects(valve.GraphicObject, product.GraphicObject, 0, 0);

            feed.SetTemperature(303.15);
            feed.SetPressure(103000.0);
            feed.SetMassFlow(1000.0 / 3600.0);
            feed.SetOverallComposition(new[] { 1.0 });
            Assert.That(fs.SolveFlowsheet2(), Is.Empty);

            // the damper passes the feed with 300 Pa at the steady pressures, into the atmosphere
            valve.CalcMode = Valve.CalculationMode.Kv_General;
            valve.Kv = 1.0;
            valve.Kv = feed.GetMassFlow() / valve.CalculateDynamicMassFlow(c.GetPressure(), product.GetPressure());
            product.SetPressure(c.GetPressure() - 300.0);
            foreach (var v in new[] { v1, v2 })
            {
                v.SetDynamicProperty("Volume", 1.0);
                v.SetDynamicProperty("Minimum Pressure", 80000.0);
            }

            var dm = fs.DynamicsManager;
            dm.IntegratorList["line"] = new DWSIM.DynamicsManager.Integrator
            {
                ID = "line", Description = "line", IntegrationStep = TimeSpan.FromSeconds(step), Duration = TimeSpan.FromSeconds(90),
                ShouldCalculateEquilibrium = true, ShouldCalculatePressureFlow = true, ShouldCalculateControl = true
            };
            dm.ScheduleList["line"] = new DWSIM.DynamicsManager.Schedule { ID = "line", Description = "line", CurrentIntegrator = "line", UseCurrentStateAsInitial = true };
            dm.CurrentSchedule = "line";
            fs.DynamicMode = true;
            var lowest = new Dictionary<string, double> { ["V-1"] = double.MaxValue, ["V-2"] = double.MaxValue };
            var run = new IntegratorRunner(fs).Run(new IntegratorRunOptions
            {
                Schedule = "line", RestoreInitialState = false,
                PostStep = e =>
                {
                    lowest["V-1"] = Math.Min(lowest["V-1"], v1.AccumulationStream.GetMassFlow());
                    lowest["V-2"] = Math.Min(lowest["V-2"], v2.AccumulationStream.GetMassFlow());
                }
            });
            Assert.That(run.Exceptions, Is.Empty, string.Join(Environment.NewLine, run.Exceptions.Select(x => x.Message)));

            TestContext.Out.WriteLine($"step {step} s: A {a.GetMassFlow() * 3600:F1} kg/h {a.GetPressure():F0} Pa, B {b.GetMassFlow() * 3600:F1} kg/h {b.GetPressure():F0} Pa, " +
                                      $"C {c.GetMassFlow() * 3600:F1} kg/h {c.GetPressure():F0} Pa; lowest holdups V-1 {lowest["V-1"]:F3} kg, V-2 {lowest["V-2"]:F3} kg");
            foreach (var s in new[] { a, b, c })
                Assert.That(s.GetMassFlow() * 3600.0, Is.EqualTo(1000.0).Within(10.0), s.GraphicObject.Tag + " carries the feed");
            Assert.That(lowest["V-1"], Is.GreaterThan(0.5), "V-1 never runs empty");
            Assert.That(lowest["V-2"], Is.GreaterThan(0.5), "V-2 never runs empty");
            Assert.That(a.GetPressure() - b.GetPressure(), Is.GreaterThan(0.0).And.LessThan(5000.0), "the pipe loses its friction drop");
        }

        /// <summary>
        /// A fan alone between two 1 m3 vessels, with a damper to the atmosphere. When the feed drops from 1000 to 800 kg/h,
        /// the fan follows its curve to the new flow. It used to keep the flow of the start of the run, because nothing
        /// gave a machine alone between two vessels a flow, so V-1 ran empty.
        /// </summary>
        [TestCase(0.5)]
        [TestCase(0.1)]
        public void AFanBetweenTwoVesselsFollowsItsCurve(double step)
        {
            var fs = new DWSIM.DynamicRunner.Flowsheet(null, null);
            fs.Init();
            fs.AddCompound("Nitrogen");
            var pp = new DWSIM.Thermodynamics.PropertyPackages.PengRobinsonPropertyPackage { Flowsheet = fs };
            fs.AddPropertyPackage(pp);

            MaterialStream Stream(string tag, DynamicsSpecType spec)
            {
                var ms = (MaterialStream)fs.SimulationObjects[fs.AddObject(ObjectType.MaterialStream, 0, 0, tag).Name];
                ms.SetFlowsheet(fs);
                ms.SetPropertyPackage(pp);
                ms.DynamicsSpec = spec;
                return ms;
            }
            Vessel Drum(string tag, MaterialStream inlet, MaterialStream gas, MaterialStream liquid)
            {
                var v = (Vessel)fs.SimulationObjects[fs.AddObject(ObjectType.Vessel, 0, 0, tag).Name];
                v.SetFlowsheet(fs);
                v.PropertyPackage = pp;
                fs.ConnectObjects(inlet.GraphicObject, v.GraphicObject, 0, 0);
                fs.ConnectObjects(v.GraphicObject, gas.GraphicObject, 0, 0);
                fs.ConnectObjects(v.GraphicObject, liquid.GraphicObject, 1, 0);
                return v;
            }

            var feed = Stream("FEED", DynamicsSpecType.Flow);
            var a = Stream("A", DynamicsSpecType.Pressure);
            var b = Stream("B", DynamicsSpecType.Pressure);
            var c = Stream("C", DynamicsSpecType.Pressure);
            var product = Stream("PRODUCT", DynamicsSpecType.Pressure);
            var v1 = Drum("V-1", feed, a, Stream("L1", DynamicsSpecType.Flow));

            // head of a fan at 2895 rpm against the actual inlet flow
            var fan = (Compressor)fs.SimulationObjects[fs.AddObject(ObjectType.Compressor, 0, 0, "C-1").Name];
            fan.SetFlowsheet(fs);
            fan.PropertyPackage = pp;
            fan.CalcMode = Compressor.CalculationMode.Curves;
            fan.ProcessPath = Compressor.ProcessPathType.Adiabatic;
            fan.AdiabaticEfficiency = 75.0;
            fan.Curves.Clear();
            var set = fan.CreateCurves();
            var head = set["HEAD"];
            head.Enabled = true;
            head.xunit = "m3/s @ P,T";
            head.yunit = "m";
            head.X = new List<double> { 0.13611, 0.15278, 0.16944, 0.18972, 0.20278, 0.21944, 0.23611, 0.25 };
            head.Y = new List<double> { 727.9, 693.7, 657.8, 612.3, 581.6, 540.4, 497.5, 460.7 };
            fan.Curves[2895] = set;
            fan.Speed = 2895;
            fan.CreateDynamicProperties();
            foreach (var name in new[] { "Rated Speed", "Current Speed", "Target Speed" }) fan.SetDynamicProperty(name, 2895.0);
            var power = (DWSIM.UnitOperations.Streams.EnergyStream)fs.SimulationObjects[fs.AddObject(ObjectType.EnergyStream, 0, 0, "E-1").Name];
            power.SetFlowsheet(fs);
            fs.ConnectObjects(a.GraphicObject, fan.GraphicObject, 0, 0);
            fs.ConnectObjects(fan.GraphicObject, b.GraphicObject, 0, 0);
            fs.ConnectObjects(power.GraphicObject, fan.GraphicObject, 0, 1);

            var v2 = Drum("V-2", b, c, Stream("L2", DynamicsSpecType.Flow));
            var valve = (Valve)fs.SimulationObjects[fs.AddObject(ObjectType.Valve, 0, 0, "DAMPER").Name];
            valve.SetFlowsheet(fs);
            valve.PropertyPackage = pp;
            valve.CalcMode = Valve.CalculationMode.DeltaP;
            valve.DeltaP = 300.0;
            fs.ConnectObjects(c.GraphicObject, valve.GraphicObject, 0, 0);
            fs.ConnectObjects(valve.GraphicObject, product.GraphicObject, 0, 0);

            feed.SetTemperature(293.15);
            feed.SetPressure(101325.0);
            feed.SetMassFlow(1000.0 / 3600.0);
            feed.SetOverallComposition(new[] { 1.0 });
            Assert.That(fs.SolveFlowsheet2(), Is.Empty);

            valve.CalcMode = Valve.CalculationMode.Kv_General;
            valve.Kv = 1.0;
            valve.Kv = feed.GetMassFlow() / valve.CalculateDynamicMassFlow(c.GetPressure(), product.GetPressure());
            product.SetPressure(c.GetPressure() - 300.0);
            foreach (var v in new[] { v1, v2 })
            {
                v.SetDynamicProperty("Volume", 1.0);
                v.SetDynamicProperty("Minimum Pressure", 50000.0);
            }

            // the feed drops when the run starts
            feed.SetMassFlow(800.0 / 3600.0);

            var dm = fs.DynamicsManager;
            dm.IntegratorList["fan"] = new DWSIM.DynamicsManager.Integrator
            {
                ID = "fan", Description = "fan", IntegrationStep = TimeSpan.FromSeconds(step), Duration = TimeSpan.FromSeconds(120),
                ShouldCalculateEquilibrium = true, ShouldCalculatePressureFlow = true, ShouldCalculateControl = true
            };
            dm.ScheduleList["fan"] = new DWSIM.DynamicsManager.Schedule { ID = "fan", Description = "fan", CurrentIntegrator = "fan", UseCurrentStateAsInitial = true };
            dm.CurrentSchedule = "fan";
            fs.DynamicMode = true;
            var last = new List<double>();
            var lowest = double.MaxValue;
            var run = new IntegratorRunner(fs).Run(new IntegratorRunOptions
            {
                Schedule = "fan", RestoreInitialState = false,
                PostStep = e =>
                {
                    lowest = Math.Min(lowest, v1.AccumulationStream.GetMassFlow());
                    last.Add(a.GetMassFlow() * 3600.0);
                    if (last.Count > 20) last.RemoveAt(0);
                }
            });
            Assert.That(run.Exceptions, Is.Empty, string.Join(Environment.NewLine, run.Exceptions.Select(x => x.Message)));

            double p1 = v1.AccumulationStream.GetPressure(), p2 = v2.AccumulationStream.GetPressure();
            double W = a.GetMassFlow();
            double rise = fan.DynamicPressureRise(W, fan.DynamicInletDensity(), a.GetMolarFlow(), 2895.0);
            TestContext.Out.WriteLine($"step {step} s: fan {W * 3600:F1} kg/h, V-1 {p1:F0} Pa, V-2 {p2:F0} Pa, rise {p2 - p1:F0} Pa against {rise:F0} Pa on the curve; " +
                                      $"flow over the last 20 steps {last.Min():F1} to {last.Max():F1} kg/h; lowest V-1 holdup {lowest:F3} kg");
            Assert.That(W * 3600.0, Is.EqualTo(800.0).Within(8.0), "the fan carries the new feed");
            Assert.That(b.GetMassFlow() * 3600.0, Is.EqualTo(800.0).Within(8.0), "into V-2");
            Assert.That(p2 - p1, Is.EqualTo(rise).Within(0.02 * rise), "the vessels stand the rise of the curve apart");
            Assert.That(last.Max() - last.Min(), Is.LessThan(8.0), "the flow settles");
            Assert.That(lowest, Is.GreaterThan(0.5), "V-1 never runs empty");
        }
    }
}
