//    Vessel depressurization (blowdown) study.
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
using System.IO;
using System.Globalization;
using System.Xml.Linq;
using System.Reflection;
using System.Threading;
using DWSIM.Interfaces;
using DWSIM.Interfaces.Enums;
using DWSIM.Interfaces.Enums.GraphicObjects;
using DWSIM.UnitOperations.UnitOperations.Auxiliary.Pipe;
using DynamicsSpecType = DWSIM.Interfaces.Enums.Dynamics.DynamicsSpecType;

namespace DWSIM.Automation.DynamicRunner.Depressurization
{
    /// <summary>How the content and the wall exchange heat during the blowdown.</summary>
    public enum DepressurizationMode
    {
        /// <summary>No fire; the content cools on expansion and exchanges heat with the wall and the ambient.</summary>
        Adiabatic = 0,
        /// <summary>API 521 pool fire on the wetted wall, with an optional flux on the dry wall.</summary>
        Fire = 1,
        /// <summary>The content keeps its temperature (the legacy vessel model); pressure only follows the mass.</summary>
        Isothermal = 2,
        /// <summary>The fire of API 521 Annex A, equation (A.1), on the outside of the wetted and the dry wall, which conducts it to the content.</summary>
        AnnexAFire = 3
    }

    /// <summary>Everything the study needs. Values in SI: Pa, K, m, s, W/m2.</summary>
    public sealed class DepressurizationInput
    {
        // fluid
        /// <summary>Name (not tag) of the material stream in the host flowsheet whose composition fills the vessel.</summary>
        public string SourceStreamName = "";
        public double InitialPressure = 50e5;
        public double InitialTemperature = 298.15;
        /// <summary>Liquid volume fraction at time zero, 0 to 1. Ignored when the flash at the initial condition has a single phase.</summary>
        public double InitialLiquidVolumeFraction = 0.0;

        // vessel
        public bool Horizontal = false;
        public double Diameter = 1.5;
        /// <summary>Tangent-to-tangent length (horizontal) or height (vertical), m.</summary>
        public double Length = 6.0;
        public string HeadType = "Ellipsoidal (2:1)";
        /// <summary>A sphere of the given diameter: the length and the head type are ignored.</summary>
        public bool Sphere = false;
        public double WallThickness = 0.010;
        public string WallMaterial = "Carbon Steel";
        /// <summary>Height of the top edge of the outlet nozzle above the vessel bottom, m (0 = at the top). Liquid leaves through it while the level is above it, a blend while the level is within the hole: a liquid-full vessel, or a pipe blown down through a hole at its end.</summary>
        public double OutletNozzleElevation = 0.0;
        /// <summary>The outlet carries the homogeneous two-phase mixture while both phases exist (a pipe blown down through a hole at its end, where the flow sweeps the liquid along).</summary>
        public bool OutletHomogeneous = false;

        // blowdown valve or restriction orifice
        /// <summary>Bore of the orifice, m. Ignored when FlowCoefficientCv is set.</summary>
        public double OrificeDiameter = 0.020;
        public double DischargeCoefficient = 0.62;
        /// <summary>Use this Cv (US gpm at 1 psi) instead of the orifice geometry when greater than zero.</summary>
        public double FlowCoefficientCv = 0.0;
        /// <summary>Pressure at the outlet of the valve (the flare header), Pa.</summary>
        public double BackPressure = 101325.0;
        /// <summary>Time for the valve to open fully, s (0 = instant).</summary>
        public double ValveOpeningTime = 0.0;
        /// <summary>Time before the valve starts to open, s: the delay to detect the fire and start the blowdown (API 521 A.3.5.3.2).</summary>
        public double ValveOpeningDelay = 0.0;
        /// <summary>The vessel doesn't have a blowdown valve: the valve stays closed and the content leaves only through the leak.</summary>
        public bool NoBlowdownValve = false;

        // leak
        /// <summary>Bore of a leak in the wall, m (0 = no leak). The leak discharges to LeakBackPressure through the liquid outlet of the vessel.</summary>
        public double LeakDiameter = 0.0;
        public double LeakDischargeCoefficient = 0.62;
        /// <summary>Height of the leak above the vessel bottom, m: liquid leaves while the level is above it, gas once it has dropped below.</summary>
        public double LeakElevation = 0.0;
        public double LeakBackPressure = 101325.0;

        // relief valve
        /// <summary>Set pressure of a relief valve on the vapor space, Pa (0 = none). The valve opens in proportion to the overpressure and is fully open at 10 % above the set pressure; it discharges to BackPressure.</summary>
        public double ReliefSetPressure = 0.0;
        /// <summary>Bore of the relief valve, m.</summary>
        public double ReliefOrificeDiameter = 0.1;

        // heat
        public DepressurizationMode Mode = DepressurizationMode.Adiabatic;
        public double AmbientTemperature = 298.15;
        /// <summary>False: the wall is ignored (a purely adiabatic content). True: metal thermal mass, wall-to-fluid and ambient heat transfer.</summary>
        public bool IncludeWallHeatTransfer = true;
        /// <summary>Multiplier on the estimated wall-to-fluid film coefficients; 1 = the natural-convection correlation as is.</summary>
        public double InternalHeatTransferFactor = 1.0;
        public double FireEnvironmentFactor = 1.0;
        public bool FireAdequateDrainage = true;
        public double FireDryWallHeatFlux = 0.0;
        public double VesselBottomElevation = 0.0;
        /// <summary>Parameters of equation (A.1) of API 521 Annex A for the AnnexAFire mode: flame emissivity, convective coefficient (W/m2.K), gas and flame temperatures (K), surface emissivity and absorptivity, and the fraction of the wall inside the fire.</summary>
        public double FireFlameEmissivity = 0.75;
        public double FireConvectiveCoefficient = 20.0;
        public double FireGasTemperature = 873.15;
        public double FireFlameTemperature = 1023.15;
        public double FireSurfaceEmissivity = 0.75;
        public double FireExposedFraction = 1.0;
        /// <summary>Passive fire protection on the outside of the wall: thickness (m, 0 = bare), conductivity (W/m.K), unit mass (kg/m3) and specific heat (J/kg.K).</summary>
        public double FireproofingThickness = 0.0;
        public double FireproofingConductivity = 0.1;
        public double FireproofingDensity = 500.0;
        public double FireproofingSpecificHeat = 1000.0;

        // integration
        public double TimeStep = 1.0;
        public double Duration = 900.0;
        /// <summary>Stop once the vessel pressure falls to this value, Pa (0 = run the whole duration).</summary>
        public double StopAtPressure = 0.0;

        /// <summary>File extension of a saved depressurization case.</summary>
        public const string FileExtension = ".dwdep";

        /// <summary>Copies every input from another case.</summary>
        public void CopyFrom(DepressurizationInput other)
        {
            foreach (var f in typeof(DepressurizationInput).GetFields(BindingFlags.Public | BindingFlags.Instance))
                f.SetValue(this, f.GetValue(other));
        }

        /// <summary>
        /// Saves the case as a small XML file (one element per input, SI units, invariant culture),
        /// so a study can be kept next to the simulation and reloaded on either interface.
        /// </summary>
        public void SaveToFile(string path)
        {
            var root = new XElement("DepressurizationCase", new XAttribute("version", 1), new XAttribute("units", "SI"));
            foreach (var f in typeof(DepressurizationInput).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object v = f.GetValue(this);
                string text = v is double d ? d.ToString("R", CultureInfo.InvariantCulture)
                            : v is bool b ? (b ? "true" : "false")
                            : v == null ? "" : v.ToString();
                root.Add(new XElement(f.Name, text));
            }
            new XDocument(root).Save(path);
        }

        /// <summary>Loads a case saved by SaveToFile. Inputs missing from the file keep their defaults; unknown elements are ignored.</summary>
        public static DepressurizationInput LoadFromFile(string path)
        {
            var doc = XDocument.Load(path);
            if (doc.Root == null || doc.Root.Name != "DepressurizationCase")
                throw new InvalidOperationException("'" + Path.GetFileName(path) + "' is not a depressurization case file.");
            var input = new DepressurizationInput();
            foreach (var f in typeof(DepressurizationInput).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var e = doc.Root.Element(f.Name);
                if (e == null) continue;
                string text = e.Value.Trim();
                if (f.FieldType == typeof(double))
                {
                    double d;
                    if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) f.SetValue(input, d);
                }
                else if (f.FieldType == typeof(bool))
                {
                    bool b;
                    if (bool.TryParse(text, out b)) f.SetValue(input, b);
                }
                else if (f.FieldType.IsEnum)
                {
                    try { f.SetValue(input, Enum.Parse(f.FieldType, text, true)); } catch { }
                }
                else if (f.FieldType == typeof(string))
                {
                    f.SetValue(input, text);
                }
            }
            return input;
        }
    }

    /// <summary>One row of the time series.</summary>
    public sealed class DepressurizationPoint
    {
        public double Time;                   // s
        public double Pressure;               // Pa
        public double Temperature;            // K, content
        public double WettedWallTemperature;  // K
        public double DryWallTemperature;     // K
        public double WettedWallHeatTransferCoefficient; // W/m2.K, liquid film on the wetted wall
        public double DryWallHeatTransferCoefficient;    // W/m2.K, vapour film on the dry wall
        public double MassFlow;               // kg/s through the valve
        public double CumulativeMass;         // kg released through the valve
        public double LeakMassFlow;           // kg/s through the leak
        public double CumulativeLeakMass;     // kg released through the leak
        public double Inventory;              // kg in the vessel
        public double VaporInventory;         // kg of vapor in the vessel
        public double ReliefMassFlow;         // kg/s through the relief valve
        public double CumulativeReliefMass;   // kg released through the relief valve
        public double LiquidLevel;            // m
        public double LiquidVolumeFraction;   // 0-1
        public double FireHeat;               // kW
        public double ValveOpening;           // %
        public double VapourFractionOut;      // molar, at the valve inlet
    }

    public sealed class DepressurizationResult
    {
        public List<DepressurizationPoint> Points = new List<DepressurizationPoint>();
        public double InitialMass, TotalMassReleased, PeakMassFlow, FinalPressure, FinalTemperature;
        /// <summary>The mass that left through the leak and through the relief valve, kg.</summary>
        public double TotalLeakMass, TotalReliefMass;
        public double MinimumFluidTemperature, MinimumWettedWallTemperature, MinimumDryWallTemperature, MaximumDryWallTemperature;
        /// <summary>Seconds to reach StopAtPressure, or null when it was not reached.</summary>
        public double? TimeToStopPressure;
        /// <summary>Seconds to halve the initial gauge pressure, or null.</summary>
        public double? TimeToHalfPressure;
        public double WettedAreaAtStart, VesselVolume;
        public List<string> Warnings = new List<string>();
        public TimeSpan Elapsed;
        public bool Aborted;
    }

    /// <summary>
    /// Runs a vessel blowdown on a private dynamic flowsheet built from the host's compounds and
    /// property package: a vessel with the study geometry and initial content, a valve sized as the
    /// blowdown orifice, and a pressure sink at the back pressure. The vessel runs its rigorous
    /// energy balance (internal energy, wetted and dry wall segments, API 521 fire) and the study
    /// collects the time series and the extremes a relief or material study needs.
    /// The unit operations are driven through late binding: this assembly stays free of the
    /// CAPE-OPEN interfaces their concrete types carry.
    /// </summary>
    public static class DepressurizationStudy
    {
        public static DepressurizationResult Run(IFlowsheet host, DepressurizationInput input,
            Action<double> progress = null, CancellationToken cancellation = default)
        {
            if (host == null) throw new ArgumentNullException(nameof(host));
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (!host.SimulationObjects.TryGetValue(input.SourceStreamName ?? "", out var srcObj) || !(srcObj is IMaterialStream source))
                throw new ArgumentException("Pick a material stream of the flowsheet as the source of the composition.");
            if (input.TimeStep <= 0 || input.Duration <= 0) throw new ArgumentException("The time step and the duration must be positive.");
            if (input.Diameter <= 0 || (input.Length <= 0 && !input.Sphere)) throw new ArgumentException("The vessel needs a diameter and a length.");
            if (input.InitialPressure <= input.BackPressure) throw new ArgumentException("The initial pressure must be above the back pressure.");

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var result = new DepressurizationResult();

            // ---- a private flowsheet with the host's compounds and property package
            var fs = new DWSIM.DynamicRunner.Flowsheet(null, null);
            fs.Init();
            var options = (DWSIM.SharedClasses.DWSIM.Flowsheet.FlowsheetVariables)fs.FlowsheetOptions;
            foreach (var kv in host.SelectedCompounds)
                options.SelectedComponents[kv.Key] = kv.Value;
            dynamic srcDyn = srcObj;
            IPropertyPackage hostPp = srcDyn.PropertyPackage as IPropertyPackage;
            if (hostPp == null) throw new ArgumentException("The source stream doesn't have a property package.");
            var pp = hostPp.Clone();
            if (pp == null) pp = (IPropertyPackage)Activator.CreateInstance(((object)hostPp).GetType());
            pp.Flowsheet = fs;
            fs.AddPropertyPackage(pp);

            dynamic Stream(string tag)
            {
                var o = fs.AddObject(ObjectType.MaterialStream, 0, 0, tag);
                dynamic ms = fs.SimulationObjects[o.Name];
                ms.SetFlowsheet(fs);
                ms.SetPropertyPackage(pp);
                return ms;
            }

            dynamic feed = Stream("Feed");
            dynamic gasOut = Stream("Gas to BDV");
            dynamic liqOut = Stream("Liquid");
            dynamic flare = Stream("Flare header");
            dynamic vessel = fs.SimulationObjects[fs.AddObject(ObjectType.Vessel, 0, 0, "Vessel").Name];
            vessel.SetFlowsheet(fs);
            vessel.PropertyPackage = pp;
            dynamic bdv = fs.SimulationObjects[fs.AddObject(ObjectType.Valve, 0, 0, "BDV").Name];
            bdv.SetFlowsheet(fs);
            bdv.PropertyPackage = pp;

            fs.ConnectObjects(feed.GraphicObject, vessel.GraphicObject, 0, 0);
            fs.ConnectObjects(vessel.GraphicObject, gasOut.GraphicObject, 0, 0);
            fs.ConnectObjects(vessel.GraphicObject, liqOut.GraphicObject, 1, 0);
            fs.ConnectObjects(gasOut.GraphicObject, bdv.GraphicObject, 0, 0);
            fs.ConnectObjects(bdv.GraphicObject, flare.GraphicObject, 0, 0);

            // a leak: an orifice on the liquid outlet of the vessel, at the height of the hole, to the atmosphere
            bool leak = input.LeakDiameter > 0;
            dynamic leakValve = null, atmosphere = null;
            if (leak)
            {
                leakValve = fs.SimulationObjects[fs.AddObject(ObjectType.Valve, 0, 0, "Leak").Name];
                leakValve.SetFlowsheet(fs);
                leakValve.PropertyPackage = pp;
                atmosphere = Stream("Atmosphere");
                fs.ConnectObjects(liqOut.GraphicObject, leakValve.GraphicObject, 0, 0);
                fs.ConnectObjects(leakValve.GraphicObject, atmosphere.GraphicObject, 0, 0);
            }

            // a relief valve on the vapor outlet of the vessel, to the flare header pressure
            bool relief = input.ReliefSetPressure > 0;
            dynamic reliefIn = null, psv = null, reliefOut = null;
            if (relief)
            {
                reliefIn = Stream("To relief valve");
                reliefOut = Stream("Relief header");
                psv = fs.SimulationObjects[fs.AddObject(ObjectType.Valve, 0, 0, "PSV").Name];
                psv.SetFlowsheet(fs);
                psv.PropertyPackage = pp;
                fs.ConnectObjects(vessel.GraphicObject, reliefIn.GraphicObject, 3, 0);
                fs.ConnectObjects(reliefIn.GraphicObject, psv.GraphicObject, 0, 0);
                fs.ConnectObjects(psv.GraphicObject, reliefOut.GraphicObject, 0, 0);
            }

            // the composition of the source, at the study's own initial condition; a whisper of feed keeps the
            // steady-state solver happy and is far too small to matter
            double[] z = source.GetOverallComposition();
            feed.SetOverallComposition(z);
            feed.SetTemperature(input.InitialTemperature);
            feed.SetPressure(input.InitialPressure);
            feed.SetMassFlow(1e-8);
            feed.DynamicsSpec = DynamicsSpecType.Flow;
            gasOut.DynamicsSpec = DynamicsSpecType.Pressure;
            liqOut.DynamicsSpec = leak ? DynamicsSpecType.Pressure : DynamicsSpecType.Flow;
            flare.DynamicsSpec = DynamicsSpecType.Pressure;
            if (leak) atmosphere.DynamicsSpec = DynamicsSpecType.Pressure;
            if (relief) { reliefIn.DynamicsSpec = DynamicsSpecType.Pressure; reliefOut.DynamicsSpec = DynamicsSpecType.Pressure; }

            // ---- blowdown valve: an orifice or a given Cv, ISA choked-flow forms in the valve's Kv mode
            Type valveType = ((object)bdv).GetType();
            SetEnum(bdv, "CalcMode", "Kv_General");
            // a vessel without a blowdown valve keeps a small closed one, so the flowsheet keeps its shape
            double bore = input.NoBlowdownValve ? 0.005 : input.OrificeDiameter;
            if (input.FlowCoefficientCv > 0 && !input.NoBlowdownValve)
            {
                SetEnum(bdv, "FlowCoefficient", "Cv");
                bdv.Kv = input.FlowCoefficientCv;
            }
            else
            {
                // the steady-state pass sizes with an equivalent Kv; the dynamic run uses the compressible
                // orifice equations (isentropic nozzle with choking) for the bore and Cd given
                SetEnum(bdv, "FlowCoefficient", "Kv");
                bdv.Kv = (double)valveType.GetMethod("KvFromOrifice", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { bore, input.DischargeCoefficient });
                bdv.UseOrificeFlow = true;
                bdv.OrificeDiameter = bore;
                bdv.OrificeDischargeCoefficient = input.DischargeCoefficient;
            }
            bool ramp = input.ValveOpeningTime > 0 || input.ValveOpeningDelay > 0 || input.NoBlowdownValve;
            bdv.EnableOpeningKvRelationship = ramp;
            SetEnum(bdv, "DefinedOpeningKvRelationShipType", "Linear");
            bdv.OpeningPct = 100.0;   // for the steady-state pass; the ramp starts closed below
            if (leak)
            {
                SetEnum(leakValve, "CalcMode", "Kv_General");
                SetEnum(leakValve, "FlowCoefficient", "Kv");
                leakValve.Kv = (double)valveType.GetMethod("KvFromOrifice", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { input.LeakDiameter, input.LeakDischargeCoefficient });
                leakValve.UseOrificeFlow = true;
                leakValve.OrificeDiameter = input.LeakDiameter;
                leakValve.OrificeDischargeCoefficient = input.LeakDischargeCoefficient;
                leakValve.EnableOpeningKvRelationship = false;
                leakValve.OpeningPct = 100.0;
            }
            if (relief)
            {
                // the steady pass only needs the relief path to carry what the vessel gives it: an outlet pressure; the
                // orifice takes over for the dynamic run
                SetEnum(psv, "CalcMode", "OutletPressure");
                psv.OutletPressure = input.BackPressure;
                SetEnum(psv, "FlowCoefficient", "Kv");
                psv.Kv = (double)valveType.GetMethod("KvFromOrifice", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { input.ReliefOrificeDiameter, input.DischargeCoefficient });
                psv.UseOrificeFlow = true;
                psv.OrificeDiameter = input.ReliefOrificeDiameter;
                psv.OrificeDischargeCoefficient = input.DischargeCoefficient;
                psv.EnableOpeningKvRelationship = true;
                SetEnum(psv, "DefinedOpeningKvRelationShipType", "Linear");
                psv.OpeningPct = 100.0;
            }

            // ---- vessel geometry and heat model
            bool horizontal = input.Horizontal && !input.Sphere;
            double length = input.Sphere ? 0.0 : input.Length;
            vessel.SelectedEquipmentType = horizontal ? "Horizontal" : "Vertical";
            vessel.HeadType = input.Sphere ? "Hemispherical" : input.HeadType;
            vessel.WallThickness = input.WallThickness;
            vessel.WallMaterial = input.WallMaterial;
            vessel.CreateDimensionsList();
            void SetDims() { vessel.Dimensions[0].Value = input.Diameter * 1000.0; vessel.Dimensions[1].Value = length; }
            SetDims();
            vessel.CreateDynamicProperties();
            vessel.SetDynamicProperty("Vessel Orientation", horizontal ? 1 : 0);
            vessel.SetDynamicProperty("Get Volume from Dimensions", true);
            vessel.SetDynamicProperty("Get Height from Dimensions", !horizontal && !input.Sphere);
            vessel.SetDynamicProperty("Height", horizontal || input.Sphere ? input.Diameter : length);
            vessel.SetDynamicProperty("Minimum Pressure", Math.Min(input.BackPressure, 101325.0) * 0.5);
            double volume = vessel.CalculateVolume();
            vessel.SetDynamicProperty("Volume", volume);
            result.VesselVolume = volume;

            bool isothermal = input.Mode == DepressurizationMode.Isothermal;
            bool fire = input.Mode == DepressurizationMode.Fire;
            bool annexA = input.Mode == DepressurizationMode.AnnexAFire;
            vessel.CalculateRigorousHeatBalance = !isothermal && (input.IncludeWallHeatTransfer || fire || annexA);
            vessel.ThermalProperties.TipoPerfil = ThermalEditorDefinitions.ThermalProfileType.Estimar_CGTC;
            vessel.ThermalProperties.Temp_amb_estimar = input.AmbientTemperature;
            vessel.ThermalProperties.Temp_amb_definir = input.AmbientTemperature;
            vessel.SetDynamicProperty("Rigorous Energy Balance (UV)", !isothermal);
            vessel.SetDynamicProperty("Split Wall (Wetted/Dry)", !isothermal && (input.IncludeWallHeatTransfer || annexA));
            vessel.SetDynamicProperty("Internal Heat Transfer Factor", input.InternalHeatTransferFactor > 0.0 ? input.InternalHeatTransferFactor : 1.0);
            vessel.SetDynamicProperty("Fire Case (API 521)", fire);
            vessel.SetDynamicProperty("Fire Environment Factor", input.FireEnvironmentFactor);
            vessel.SetDynamicProperty("Fire Adequate Drainage", input.FireAdequateDrainage);
            vessel.SetDynamicProperty("Fire Dry Wall Heat Flux", input.FireDryWallHeatFlux);
            vessel.SetDynamicProperty("Vessel Bottom Elevation", input.VesselBottomElevation);
            vessel.SetDynamicProperty("Fire Case (API 521 Annex A)", annexA);
            vessel.SetDynamicProperty("Annex A Flame Emissivity", input.FireFlameEmissivity);
            vessel.SetDynamicProperty("Annex A Convective Coefficient", input.FireConvectiveCoefficient);
            vessel.SetDynamicProperty("Annex A Gas Temperature", input.FireGasTemperature);
            vessel.SetDynamicProperty("Annex A Flame Temperature", input.FireFlameTemperature);
            vessel.SetDynamicProperty("Annex A Surface Emissivity", input.FireSurfaceEmissivity);
            vessel.SetDynamicProperty("Annex A Exposed Fraction", input.FireExposedFraction);
            vessel.SetDynamicProperty("Fireproofing Thickness", Math.Max(0.0, input.FireproofingThickness));
            vessel.SetDynamicProperty("Fireproofing Conductivity", input.FireproofingConductivity);
            vessel.SetDynamicProperty("Fireproofing Density", input.FireproofingDensity);
            vessel.SetDynamicProperty("Fireproofing Specific Heat", input.FireproofingSpecificHeat);
            if (leak)
            {
                vessel.SetDynamicProperty("Liquid Outlet Nozzle Elevation", Math.Max(0.0, input.LeakElevation));
                vessel.SetDynamicProperty("Liquid Outlet Transition Height", Math.Max(0.01, input.LeakDiameter));
            }
            vessel.SetDynamicProperty("Gas Outlet Nozzle Elevation", input.OutletNozzleElevation);
            vessel.SetDynamicProperty("Gas Outlet Homogeneous", input.OutletHomogeneous);
            // a nozzle below the top is a hole in the wall: the outlet passes a blend while the level is
            // within the hole, so the transition band is the hole diameter below its top edge
            vessel.SetDynamicProperty("Gas Outlet Transition Height", input.OutletNozzleElevation > 0 ? Math.Max(0.01, input.OrificeDiameter) : 0.01);

            // ---- steady state, then the initial content
            // The steady pass only has to solve the flowsheet once so the dynamic run starts from valid
            // streams; the content is set afterwards. An all-liquid feed leaves the gas outlet and the
            // BDV without flow, so the pass runs the feed at a state that carries vapour.
            SteadyPassState(fs, feed, pp, z, input, result);
            var errors = fs.SolveFlowsheet2();
            if (errors.Count > 0)
                throw new Exception("The study flowsheet did not solve: " + string.Join("; ", errors.Select(e => e.Message)));
            SetDims();   // the steady-state pass rewrites the dimensions from its own sizing
            flare.SetPressure(input.BackPressure);
            if (leak) atmosphere.SetPressure(input.LeakBackPressure);
            else liqOut.SetMassFlow(0.0);
            if (relief) { SetEnum(psv, "CalcMode", "Kv_General"); reliefOut.SetPressure(input.BackPressure); psv.OpeningPct = 0.0; }
            if (ramp) bdv.OpeningPct = input.NoBlowdownValve || input.ValveOpeningDelay > 0 || input.ValveOpeningTime > 0 ? 0.0 : 100.0;

            double liquidFraction = SetInitialContent(fs, vessel, feed, pp, z, input, volume, result);
            result.InitialMass = vessel.AccumulationStream.GetMassFlow();
            double h0 = vessel.LiquidHeightFromFraction(liquidFraction, input.Diameter, length);
            result.WettedAreaAtStart = vessel.WettedArea(h0, input.Diameter, input.Diameter + input.WallThickness, length);

            // ---- integrator
            var integrator = new DWSIM.DynamicsManager.Integrator
            {
                ID = "depressurization", Description = "Depressurization",
                IntegrationStep = TimeSpan.FromSeconds(input.TimeStep),
                Duration = TimeSpan.FromSeconds(input.Duration),
                ShouldCalculateEquilibrium = true, ShouldCalculatePressureFlow = true, ShouldCalculateControl = true
            };
            var schedule = new DWSIM.DynamicsManager.Schedule { ID = "depressurization", Description = "Depressurization", CurrentIntegrator = "depressurization", UseCurrentStateAsInitial = true };
            fs.DynamicsManager.IntegratorList["depressurization"] = integrator;
            fs.DynamicsManager.ScheduleList["depressurization"] = schedule;
            fs.DynamicsManager.CurrentSchedule = "depressurization";

            double t = 0.0, cumulative = 0.0, cumulativeLeak = 0.0, cumulativeRelief = 0.0, p0 = input.InitialPressure;
            double halfTarget = input.BackPressure + 0.5 * (p0 - input.BackPressure);
            bool stop = false;

            result.Points.Add(Snapshot(vessel, gasOut, bdv, 0.0, 0.0, leak ? liqOut : null, 0.0, relief ? reliefIn : null, 0.0));

            var runner = new IntegratorRunner(fs);
            var run = runner.Run(new IntegratorRunOptions
            {
                Schedule = "depressurization",
                RestoreInitialState = false,
                EnableHistorian = false,
                CancellationToken = cancellation,
                AbortRequested = () => stop,
                PreStep = _ =>
                {
                    if (input.NoBlowdownValve) bdv.OpeningPct = 0.0;
                    else if (ramp)
                    {
                        // closed through the delay, then open over the opening time
                        double since = t + input.TimeStep - Math.Max(0.0, input.ValveOpeningDelay);
                        bdv.OpeningPct = since <= 0 ? 0.0 : input.ValveOpeningTime > 0 ? Math.Min(100.0, 100.0 * since / input.ValveOpeningTime) : 100.0;
                    }
                    if (relief)
                    {
                        // opens in proportion to the overpressure, fully open at 10 % above the set pressure
                        double p = result.Points[result.Points.Count - 1].Pressure;
                        psv.OpeningPct = Math.Max(0.0, Math.Min(100.0, 100.0 * (p - input.ReliefSetPressure) / (0.1 * input.ReliefSetPressure)));
                    }
                },
                PostStep = _ =>
                {
                    t += input.TimeStep;
                    cumulative += (double)gasOut.GetMassFlow() * input.TimeStep;
                    if (leak) cumulativeLeak += Math.Max(0.0, (double)liqOut.GetMassFlow()) * input.TimeStep;
                    if (relief) cumulativeRelief += Math.Max(0.0, (double)reliefIn.GetMassFlow()) * input.TimeStep;
                    var pt = Snapshot(vessel, gasOut, bdv, t, cumulative, leak ? liqOut : null, cumulativeLeak, relief ? reliefIn : null, cumulativeRelief);
                    result.Points.Add(pt);
                    if (result.TimeToHalfPressure == null && pt.Pressure <= halfTarget) result.TimeToHalfPressure = t;
                    if (input.StopAtPressure > 0 && result.TimeToStopPressure == null && pt.Pressure <= input.StopAtPressure)
                    {
                        result.TimeToStopPressure = t;
                        stop = true;
                    }
                    progress?.Invoke(Math.Min(1.0, t / input.Duration));
                }
            });

            if (run.Exceptions.Count > 0)
                result.Warnings.Add("The integration stopped early: " + run.Exceptions[0].Message);
            result.Aborted = cancellation.IsCancellationRequested;

            // ---- summary
            var pts = result.Points;
            result.TotalMassReleased = cumulative;
            result.TotalLeakMass = cumulativeLeak;
            result.TotalReliefMass = cumulativeRelief;
            result.PeakMassFlow = pts.Max(p => p.MassFlow);
            result.FinalPressure = pts[pts.Count - 1].Pressure;
            result.FinalTemperature = pts[pts.Count - 1].Temperature;
            result.MinimumFluidTemperature = pts.Min(p => p.Temperature);
            result.MinimumWettedWallTemperature = pts.Min(p => p.WettedWallTemperature);
            result.MinimumDryWallTemperature = pts.Min(p => p.DryWallTemperature);
            result.MaximumDryWallTemperature = pts.Max(p => p.DryWallTemperature);
            if (input.StopAtPressure > 0 && result.TimeToStopPressure == null)
                result.Warnings.Add("The target pressure was not reached within the duration.");
            if (isothermal)
                result.Warnings.Add("Isothermal mode: the content keeps its temperature, so the minimum temperatures are not meaningful.");
            result.Elapsed = sw.Elapsed;
            return result;
        }

        /// <summary>A nullable double read through late binding comes back boxed or null.</summary>
        private static double N(object v) => v == null ? 0.0 : Convert.ToDouble(v);

        /// <summary>Sets an enum-typed property by member name, without a compile-time reference to the enum.</summary>
        private static void SetEnum(object target, string property, string member)
        {
            var pi = target.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance)
                     ?? throw new MissingMemberException(target.GetType().Name, property);
            pi.SetValue(target, Enum.Parse(pi.PropertyType, member));
        }

        private static DepressurizationPoint Snapshot(dynamic vessel, dynamic gasOut, dynamic bdv, double t, double cumulative, dynamic leakOut, double cumulativeLeak, dynamic reliefIn, double cumulativeRelief)
        {
            double Dyn(string n) { object v = vessel.GetDynamicProperty(n); return v == null ? 0.0 : Convert.ToDouble(v); }
            dynamic acc = vessel.AccumulationStream;
            double vol = Dyn("Volume");
            double liqVol = acc == null ? 0.0 : N(acc.Phases[1].Properties.volumetric_flow);
            return new DepressurizationPoint
            {
                Time = t,
                Pressure = t == 0.0 && acc != null ? (double)acc.GetPressure() : Dyn("Operating Pressure"),
                Temperature = acc == null ? 0.0 : (double)acc.GetTemperature(),
                WettedWallTemperature = (double)vessel.WallTemperatureWetted,
                DryWallTemperature = (double)vessel.WallTemperatureDry,
                WettedWallHeatTransferCoefficient = Dyn("Wetted Wall Heat Transfer Coefficient"),
                DryWallHeatTransferCoefficient = Dyn("Dry Wall Heat Transfer Coefficient"),
                MassFlow = t == 0.0 ? 0.0 : (double)gasOut.GetMassFlow(),
                CumulativeMass = cumulative,
                LeakMassFlow = t == 0.0 || leakOut == null ? 0.0 : Math.Max(0.0, (double)leakOut.GetMassFlow()),
                CumulativeLeakMass = cumulativeLeak,
                Inventory = acc == null ? 0.0 : (double)acc.GetMassFlow(),
                VaporInventory = acc == null ? 0.0 : N(acc.Phases[2].Properties.massflow),
                ReliefMassFlow = t == 0.0 || reliefIn == null ? 0.0 : Math.Max(0.0, (double)reliefIn.GetMassFlow()),
                CumulativeReliefMass = cumulativeRelief,
                LiquidLevel = Dyn("Liquid Level"),
                LiquidVolumeFraction = vol > 0 ? Math.Min(1.0, liqVol / vol) : 0.0,
                FireHeat = Dyn("Fire Heat Input"),
                ValveOpening = (double)bdv.OpeningPct,
                VapourFractionOut = N(gasOut.Phases[2].Properties.molarfraction)
            };
        }

        /// <summary>
        /// Fills the vessel with the flash of the source composition at the initial pressure and
        /// temperature: liquid to the requested volume fraction, vapour above it. Returns the liquid
        /// volume fraction actually used.
        /// </summary>
        /// <summary>Puts the feed at the initial state, or at a state with vapour when the initial state is all liquid.</summary>
        private static void SteadyPassState(DWSIM.DynamicRunner.Flowsheet fs, dynamic feed, dynamic pp, double[] z, DepressurizationInput input, DepressurizationResult result)
        {
            foreach (var (T, P) in new[] { (input.InitialTemperature, input.InitialPressure), (input.InitialTemperature, input.BackPressure), (input.InitialTemperature + 150.0, input.BackPressure) })
            {
                dynamic probe = feed.Clone();
                probe.SetFlowsheet(fs);
                probe.SetPropertyPackage(pp);
                probe.SetOverallComposition(z);
                probe.SetTemperature(T);
                probe.SetPressure(P);
                probe.SetMassFlow(1.0);
                probe.SpecType = StreamSpec.Temperature_and_Pressure;
                try { probe.Calculate(); } catch { continue; }
                if (N(probe.Phases[2].Properties.molarfraction) > 1e-6)
                {
                    feed.SetTemperature(T);
                    feed.SetPressure(P);
                    return;
                }
            }
        }

        private static double SetInitialContent(DWSIM.DynamicRunner.Flowsheet fs, dynamic vessel, dynamic feed,
            IPropertyPackage pp, double[] z, DepressurizationInput input, double volume, DepressurizationResult result)
        {
            dynamic probe = feed.Clone();
            probe.SetFlowsheet(fs);
            probe.SetPropertyPackage(pp);
            probe.SetOverallComposition(z);
            probe.SetTemperature(input.InitialTemperature);
            probe.SetPressure(input.InitialPressure);
            probe.SetMassFlow(1.0);
            probe.SpecType = StreamSpec.Temperature_and_Pressure;
            probe.Calculate();

            double vapFrac = N(probe.Phases[2].Properties.molarfraction);
            double f = Math.Min(1.0, Math.Max(0.0, input.InitialLiquidVolumeFraction));
            int n = probe.Phases[0].Compounds.Count;
            double[] wl = new double[n], wg = new double[n];
            double rl = N(probe.Phases[1].Properties.density), rg = N(probe.Phases[2].Properties.density);
            int i = 0;
            foreach (dynamic c in probe.Phases[0].Compounds.Values)
            {
                string name = c.Name;
                wl[i] = N(probe.Phases[1].Compounds[name].MassFraction);
                wg[i] = N(probe.Phases[2].Compounds[name].MassFraction);
                i++;
            }

            double[] w;
            double mass;
            if (vapFrac >= 1.0 - 1e-6 || rl <= 0.0)
            {
                if (f > 0) result.Warnings.Add("The fluid is all vapor at the initial condition; the vessel starts gas-filled.");
                f = 0.0;
                w = wg; mass = rg * volume;
                // a dense fluid the flash calls vapour (CO2 + 6 % N2 at 298 K and 140 bar): the vessel's volume
                // flashes give it the dense-phase volume, not the stream's vapour density, so fill from that surface
                // as the liquid-full vessel does below; an ordinary gas has the same volume on both and keeps rg
                try
                {
                    dynamic ppd = pp;
                    ppd.CurrentMaterialStream = probe;
                    double vm = (double)ppd.FlashBase.MixtureMolarVolumeAtTP(z, input.InitialTemperature, input.InitialPressure, ppd);
                    double mw = (double)ppd.AUX_MMM(z);
                    double mv = volume / vm * mw / 1000.0;
                    if (vm > 0 && !double.IsNaN(vm) && Math.Abs(mv / mass - 1.0) > 1e-6) mass = mv;
                }
                catch { }
            }
            else if (vapFrac <= 1e-6 || rg <= 0.0 || f >= 0.999)
            {
                if (f < 1 && vapFrac <= 1e-6) result.Warnings.Add("The fluid is all liquid at the initial condition; the vessel starts liquid-full.");
                f = 1.0;
                if (vapFrac <= 1e-6) w = wl;
                else
                {
                    // the overall composition, the vessel being full of the two-phase mixture
                    var wo = new List<double>();
                    foreach (dynamic c in probe.Phases[0].Compounds.Values) wo.Add(N(c.MassFraction));
                    w = wo.ToArray();
                }
                mass = rl * volume;
                // a liquid-full vessel: fill from the volume surface the vessel's flashes use (the
                // compressed liquid takes its compression from the equation of state there), so the
                // first step does not start with a pressure jump
                try
                {
                    dynamic ppd = pp;
                    ppd.CurrentMaterialStream = probe;
                    double vm = (double)ppd.FlashBase.MixtureMolarVolumeAtTP(z, input.InitialTemperature, input.InitialPressure, ppd);
                    double mw = (double)ppd.AUX_MMM(z);
                    if (vm > 0 && !double.IsNaN(vm)) mass = volume / vm * mw / 1000.0;
                }
                catch { }
            }
            else
            {
                double ml = f * volume * rl, mg = (1 - f) * volume * rg;
                mass = ml + mg;
                w = wl.Select((x, k) => (ml * x + mg * wg[k]) / mass).ToArray();
            }

            dynamic acc = feed.Clone();
            acc.SetFlowsheet(fs);
            acc.SetPropertyPackage(pp);
            acc.SetOverallMassComposition(w);
            acc.SetMassFlow(mass);
            acc.SetTemperature(input.InitialTemperature);
            acc.SetPressure(input.InitialPressure);
            acc.SpecType = StreamSpec.Temperature_and_Pressure;
            acc.Calculate();
            vessel.AccumulationStream = acc;
            vessel.WallTemperature = input.InitialTemperature;
            vessel.WallTemperatureWetted = input.InitialTemperature;
            vessel.WallTemperatureDry = input.InitialTemperature;
            vessel.SetDynamicProperty("Liquid Level", f * Convert.ToDouble(vessel.GetDynamicProperty("Height")));
            return f;
        }
    }
}
