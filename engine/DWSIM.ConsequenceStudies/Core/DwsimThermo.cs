using System;
using System.Collections.Generic;
using System.Linq;
using DWSIM.Thermodynamics.CalculatorInterface;
using DWSIM.Thermodynamics.BaseClasses;

namespace DWSIM.ConsequenceStudies.Core
{
    /// <summary>
    /// Thin wrapper around DWSIM's calculator interface (DWSIM.Thermodynamics.CalculatorInterface.Calculator):
    /// the compound databases, the property packages and the PT, PH and PS flashes that the source terms and
    /// the cloud thermodynamics use.
    /// </summary>
    public static class DwsimThermo
    {
        private static Calculator _calc;
        private static List<string> _availableCompounds;
        private static string _propPackName = "Peng-Robinson 1978 (PR78)";
        // the property package of the flowsheet a source points at, rebuilt from the simulation file; when it is
        // set, every flash goes through it, with its interaction parameters and settings
        private static DWSIM.Thermodynamics.PropertyPackages.PropertyPackage _flowsheetPackage;
        private static readonly Dictionary<string, CompoundInfo> _compoundCache =
            new Dictionary<string, CompoundInfo>(StringComparer.OrdinalIgnoreCase);

        /// <summary>True once <see cref="Initialize"/> has loaded the DWSIM
        /// compound databases (chemsep, dwsim, biodiesel, electrolyte, chedl).</summary>
        public static bool IsAvailable => _calc != null;

        /// <summary>The underlying DWSIM calculator (null until <see cref="Initialize"/>).</summary>
        public static Calculator CoreCalculator => _calc;

        /// <summary>Name of the property package in use.</summary>
        public static string PropertyPackageName => _propPackName;

        /// <summary>A new property-package instance (with the compound database attached) for repeated flash calls.</summary>
        public static DWSIM.Thermodynamics.PropertyPackages.PropertyPackage CreatePropertyPackageInstance()
        {
            if (_calc == null) return null;
            if (_flowsheetPackage != null) return _flowsheetPackage;
            try { return _calc.GetPropPackInstance(_propPackName); } catch (Exception ex) { LastError = ex.Message; return null; }
        }

        /// <summary>True while the flashes go through a property package of a flowsheet (<see cref="UsePropertyPackage"/>).</summary>
        public static bool UsesFlowsheetPackage => _flowsheetPackage != null;

        /// <summary>
        /// Makes every later flash use the property package of a flowsheet, rebuilt from its element in the
        /// simulation file (the &lt;PropertyPackage&gt; element that DWSIM writes, with its Type, ComponentName,
        /// interaction parameters and settings). Returns null when it worked, or the reason it didn't; the
        /// named package stays in use then.
        /// </summary>
        public static string UsePropertyPackage(System.Xml.Linq.XElement packageData)
        {
            if (!Initialize()) return LastError;
            if (packageData == null) return "The property package data is empty.";
            try
            {
                string name = (string)packageData.Element("ComponentName") ?? "";
                string typeName = (string)packageData.Element("Type") ?? "";
                DWSIM.Thermodynamics.PropertyPackages.PropertyPackage pp = null;
                var type = typeof(DWSIM.Thermodynamics.PropertyPackages.PropertyPackage).Assembly.GetType(typeName)
                    ?? AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(typeName)).FirstOrDefault(x => x != null);
                if (type != null)
                    pp = (DWSIM.Thermodynamics.PropertyPackages.PropertyPackage)Activator.CreateInstance(type, true);
                if (pp == null) return "The property package " + name + " (" + typeName + ") isn't available here.";
                pp.LoadData(packageData.Elements().ToList());
                _calc.TransferCompounds(pp);
                _flowsheetPackage = pp;
                if (!string.IsNullOrEmpty(name)) _propPackName = name;
                return null;
            }
            catch (Exception ex)
            {
                var root = ex;
                while (root.InnerException != null) root = root.InnerException;
                return root.GetType().Name + ": " + root.Message;
            }
        }

        /// <summary>Goes back to the named property package (<see cref="SetPropertyPackage"/>).</summary>
        public static void UseNamedPropertyPackage() => _flowsheetPackage = null;

        /// <summary>Last error message from a failed Initialize/Compute call.</summary>
        public static string LastError { get; private set; } = "";

        /// <summary>Loads the DWSIM Calculator and primes the compound catalog.
        /// The <paramref name="dwsimInstallPath"/> parameter is accepted for backward
        /// compatibility with the old reflection wrapper but is ignored — DWSIM
        /// is a direct project reference, so no install path is needed.</summary>
        public static bool Initialize(string dwsimInstallPath = null)
        {
            if (_calc != null) return true;
            LastError = "";
            try
            {
                _calc = new Calculator();
                _calc.Initialize();
                _availableCompounds = null; // force re-enumeration
                return true;
            }
            catch (Exception ex)
            {
                var root = ex;
                while (root.InnerException != null) root = root.InnerException;
                LastError = "DWSIM.Calculator.Initialize: " + root.GetType().Name + " — " + root.Message;
                _calc = null;
                return false;
            }
        }

        /// <summary>Returns the list of all compounds loaded by DWSIM
        /// (typically ~700-1000 from ChemSep + DWSIM + biodiesel + electrolyte
        /// + ChEDL databases).</summary>
        public static IReadOnlyList<string> AvailableCompounds()
        {
            if (!IsAvailable) return new List<string>();
            if (_availableCompounds != null) return _availableCompounds;
            try
            {
                _availableCompounds = _calc.AvailableCompounds.Keys
                    .Select(k => k.ToString())
                    .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                return _availableCompounds;
            }
            catch (Exception ex)
            {
                LastError = "AvailableCompounds: " + ex.Message;
                return new List<string>();
            }
        }

        /// <summary>Drops the cached compound list and property cache. Call when
        /// the underlying Calculator state needs to be rebuilt.</summary>
        public static void ResetFlowsheetCache()
        {
            _availableCompounds = null;
            _compoundCache.Clear();
        }

        /// <summary>Sets the property package used for subsequent flash calls.
        /// Common values: "Peng-Robinson 1978 (PR78)", "Peng-Robinson (PR)",
        /// "Soave-Redlich-Kwong (SRK)", "Raoult's Law". Use <see cref="GetPropertyPackageList"/>
        /// to enumerate the installed packages.</summary>
        public static void SetPropertyPackage(string name)
        {
            if (!string.IsNullOrWhiteSpace(name)) { _propPackName = name; _flowsheetPackage = null; }
        }

        /// <summary>Returns the list of available property package names from DWSIM.</summary>
        public static IReadOnlyList<string> GetPropertyPackageList()
        {
            if (!IsAvailable) return new List<string>();
            try { return _calc.GetPropPackList(); }
            catch (Exception ex)
            {
                LastError = "GetPropPackList: " + ex.Message;
                return new List<string>();
            }
        }

        /// <summary>Constant per-compound properties pulled from DWSIM's database.
        /// All units are SI: M [kg/mol], Tc [K], Pc [Pa], Tb [K]. ω is dimensionless.</summary>
        public sealed class CompoundInfo
        {
            public string Name;
            public double MolarMassKgMol;
            public double CriticalTemperatureK;
            public double CriticalPressurePa;
            public double AcentricFactor;
            public double NormalBoilingPointK;
            public double CriticalVolumeM3Mol;
        }

        /// <summary>Looks up constant properties of a single compound. Cached.
        /// Returns null when the compound is unknown.</summary>
        public static CompoundInfo GetCompoundInfo(string compoundName)
        {
            if (string.IsNullOrEmpty(compoundName) || !IsAvailable) return null;
            if (_compoundCache.TryGetValue(compoundName, out var cached)) return cached;
            try
            {
                if (!_calc.AvailableCompounds.TryGetValue(compoundName, out var cp)) return null;
                var info = new CompoundInfo
                {
                    Name = compoundName,
                    // DWSIM stores Molar_Weight in g/mol; convert to kg/mol.
                    MolarMassKgMol      = cp.Molar_Weight / 1000.0,
                    CriticalTemperatureK = cp.Critical_Temperature,
                    CriticalPressurePa   = cp.Critical_Pressure,
                    AcentricFactor       = cp.Acentric_Factor,
                    NormalBoilingPointK  = cp.Normal_Boiling_Point,
                    // DWSIM stores Critical_Volume in L/mol; convert to m³/mol.
                    CriticalVolumeM3Mol  = cp.Critical_Volume / 1000.0,
                };
                _compoundCache[compoundName] = info;
                return info;
            }
            catch (Exception ex)
            {
                LastError = "GetCompoundInfo: " + ex.Message;
                return null;
            }
        }

        /// <summary>Container returned by <see cref="ComputeMixtureProperties"/>.</summary>
        public sealed class MixtureProperties
        {
            public double MolarMassKgMol;     // mixture molar mass
            public double DensityKgM3;        // mass density at T, P
            public double ViscosityPaS;       // dynamic viscosity
            public double CpJPerKgK;          // specific heat capacity
            public double VaporFraction;      // 0 = all liquid, 1 = all vapor
            public double GammaCpCv;          // ratio Cp/Cv
            public string Error;
        }

        /// <summary>Runs a PT flash on the supplied mole-fraction mixture and
        /// returns aggregate mixture properties (M, ρ, μ, Cp, γ, vapor fraction).
        /// Composition is normalised before sending to DWSIM.</summary>
        public static MixtureProperties ComputeMixtureProperties(
            IDictionary<string, double> moleFractions,
            double temperatureK,
            double pressurePa)
        {
            var result = new MixtureProperties();
            if (!IsAvailable) { result.Error = "DWSIM not initialised."; return result; }
            if (moleFractions == null || moleFractions.Count == 0)
            { result.Error = "Empty mixture composition."; return result; }
            try
            {
                double sum = 0;
                foreach (var v in moleFractions.Values) sum += v;
                if (sum <= 0) { result.Error = "All mole fractions are zero."; return result; }

                var compounds = moleFractions.Keys.ToArray();
                var fracs = compounds.Select(k => moleFractions[k] / sum).ToArray();

                // One stream flashed at (T, P) with the package, as DWSIM computes its streams: the phase
                // properties depend on each other (the vapor viscosity is corrected with the phase density), so
                // they are read from the same flash.
                var ms = FlashStream(compounds, fracs, temperatureK, pressurePa);
                double xv = ms.Phases[2].Properties.molarfraction.GetValueOrDefault();
                result.VaporFraction = xv;
                result.MolarMassKgMol = SumMolarMass(compounds, fracs);

                // the dominant phase; DWSIM keeps cp and cv in kJ/(kg K) on the phase
                var props = (xv >= 0.5 ? ms.Phases[2] : ms.Phases[3]).Properties;
                result.DensityKgM3 = props.density.GetValueOrDefault();
                result.ViscosityPaS = props.viscosity.GetValueOrDefault();
                result.CpJPerKgK = props.heatCapacityCp.GetValueOrDefault() * 1000.0;
                double cv = props.heatCapacityCv.GetValueOrDefault() * 1000.0;
                result.GammaCpCv = cv > 0 ? result.CpJPerKgK / cv : double.NaN;
                if (!(result.DensityKgM3 > 0) || !(result.CpJPerKgK > 0) || !(result.ViscosityPaS > 0) || double.IsNaN(result.GammaCpCv))
                    result.Error = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "The property package didn't give the properties of the mixture at {0:F2} K and {1:F0} Pa.", temperatureK, pressurePa);
                return result;
            }
            catch (Exception ex)
            {
                var root = ex;
                while (root.InnerException != null) root = root.InnerException;
                result.Error = root.GetType().Name + ": " + root.Message;
                return result;
            }
        }

        /// <summary>Result of an isenthalpic (PH) flash: post-expansion state.</summary>
        public sealed class PHFlashResult
        {
            public double TemperatureK;        // resulting temperature
            public double VaporFraction;       // mass fraction in vapor phase (0..1)
            public double DensityKgM3;         // density at the flash state (dominant phase)
            public string Error;
        }

        /// <summary>Performs an isenthalpic (Joule-Thomson) flash at a given pressure.
        /// Use to model adiabatic free expansion of a pressurised fluid through an orifice
        /// or valve: from vessel state (P_v, T_v) compute h_vessel via <see cref="GetMassEnthalpyKJperKg"/>,
        /// then call this with (P_ambient, h_vessel) to obtain the post-expansion T and vapor fraction.
        /// Returns NaN values + Error string on failure.</summary>
        public static PHFlashResult PHFlash(
            IDictionary<string, double> moleFractions,
            double pressurePa,
            double massEnthalpyKJPerKg,
            double initialTKEstimate = 300.0)
        {
            var res = new PHFlashResult();
            if (!IsAvailable) { res.Error = "DWSIM not initialised."; return res; }
            try
            {
                double sum = 0;
                foreach (var v in moleFractions.Values) sum += v;
                if (sum <= 0) { res.Error = "All mole fractions are zero."; return res; }

                var compounds = moleFractions.Keys.ToArray();
                var fracs = compounds.Select(k => moleFractions[k] / sum).ToArray();

                // PH flash matrix layout (DWSIM Calculator.PHFlash):
                //   row 0:        phase labels (string)
                //   row 1:        phase mole fractions
                //   rows 2..N+1:  compound mole fractions per phase
                //   row N+2 @ col 0: final temperature in K
                var flash = _flowsheetPackage != null
                    ? _calc.PHFlash(_flowsheetPackage, 2, pressurePa, massEnthalpyKJPerKg,
                        compounds, fracs, null, null, null, null, initialTKEstimate)
                    : _calc.PHFlash(_propPackName, 2, pressurePa, massEnthalpyKJPerKg,
                        compounds, fracs, null, null, null, null, initialTKEstimate);

                int nPhases = flash.GetLength(1);
                double xvMole = 0;
                for (int p = 0; p < nPhases; p++)
                {
                    var lbl = flash[0, p] as string ?? "";
                    if (lbl.Equals("Vapor", StringComparison.OrdinalIgnoreCase))
                    {
                        if (flash[1, p] is double f) xvMole += f;
                        else if (flash[1, p] != null) xvMole += Convert.ToDouble(flash[1, p]);
                    }
                }

                // Final temperature from the last row.
                int tRow = compounds.Length + 2;
                double T;
                var tObj = flash[tRow, 0];
                if (tObj is double td) T = td;
                else T = Convert.ToDouble(tObj);

                res.TemperatureK = T;

                // For mass-based vapor fraction we need the vapor and liquid molar masses;
                // for a single-compound flash, mass fraction == mole fraction.
                if (compounds.Length == 1)
                {
                    res.VaporFraction = xvMole;
                }
                else
                {
                    // Approximate: mass fraction ≈ mole fraction when mol weights are
                    // close. For accurate multi-component we'd need the per-phase
                    // molar mass which requires extra CalcProp calls. Single-compound
                    // covers all current use cases (pure Cl2/NH3/CO2 releases).
                    res.VaporFraction = xvMole;
                }

                // Density of the dominant phase at the flash state.
                string label = xvMole >= 0.5 ? "Vapor" : "Liquid";
                res.DensityKgM3 = CalcProp("density", label, "Mass",
                    compounds, fracs, T, pressurePa);
                if (double.IsNaN(res.DensityKgM3) || res.DensityKgM3 <= 0)
                {
                    // Ideal-gas fallback for vapor; rough water-like default for liquid.
                    double M = SumMolarMass(compounds, fracs);
                    res.DensityKgM3 = xvMole >= 0.5
                        ? pressurePa * M / (8.314 * Math.Max(T, 100.0))
                        : 1000.0;
                }
                return res;
            }
            catch (Exception ex)
            {
                var root = ex;
                while (root.InnerException != null) root = root.InnerException;
                res.Error = root.GetType().Name + ": " + root.Message;
                return res;
            }
        }

        /// <summary>Returns the mass enthalpy (kJ/kg) of a mixture at given T, P.
        /// Runs a PT flash internally to determine which phase is present then
        /// queries the property package for h_mass on that phase. Falls back to
        /// NaN on failure.</summary>
        public static double GetMassEnthalpyKJperKg(
            IDictionary<string, double> moleFractions,
            double temperatureK,
            double pressurePa)
        {
            if (!IsAvailable) return double.NaN;
            try
            {
                double sum = 0;
                foreach (var v in moleFractions.Values) sum += v;
                if (sum <= 0) return double.NaN;

                var compounds = moleFractions.Keys.ToArray();
                var fracs = compounds.Select(k => moleFractions[k] / sum).ToArray();

                // the enthalpy of the whole mixture (both phases when the fluid is two-phase), in kJ/kg as DWSIM keeps it
                var ms = FlashStream(compounds, fracs, temperatureK, pressurePa);
                double h = ms.Phases[0].Properties.enthalpy.GetValueOrDefault(double.NaN);
                return double.IsInfinity(h) ? double.NaN : h;
            }
            catch
            {
                return double.NaN;
            }
        }

        /// <summary>
        /// A material stream of the mixture at (T, P), flashed and with its phase properties computed by the property
        /// package in use (the flowsheet's, or the named one), as DWSIM computes the streams of a flowsheet.
        /// </summary>
        private static DWSIM.Thermodynamics.Streams.MaterialStream FlashStream(string[] compounds, double[] fracs, double temperatureK, double pressurePa)
        {
            var pp = _flowsheetPackage ?? NamedPackage();
            _calc.TransferCompounds(pp);
            var ms = new DWSIM.Thermodynamics.Streams.MaterialStream("", "");
            foreach (var phase in ms.Phases.Values)
                foreach (var c in compounds)
                    phase.Compounds.Add(c, new DWSIM.Thermodynamics.BaseClasses.Compound(c, "") { ConstantProperties = pp._availablecomps[c] });
            pp._selectedcomps.Clear();
            foreach (var c in compounds) pp._selectedcomps.Add(c, pp._availablecomps[c]);
            for (int i = 0; i < compounds.Length; i++)
                ms.Phases[0].Compounds[compounds[i]].MoleFraction = fracs[i];
            ms.Phases[0].Properties.temperature = temperatureK;
            ms.Phases[0].Properties.pressure = pressurePa;
            ms.Phases[0].Properties.molarflow = 1.0;
            ms.PropertyPackage = pp;
            pp.CurrentMaterialStream = ms;
            ms.Calculate(true, true);
            return ms;
        }

        private static DWSIM.Thermodynamics.PropertyPackages.PropertyPackage _namedPackage;
        private static string _namedPackageName;

        /// <summary>An instance of the named package, kept between flashes.</summary>
        private static DWSIM.Thermodynamics.PropertyPackages.PropertyPackage NamedPackage()
        {
            if (_namedPackage == null || _namedPackageName != _propPackName)
            {
                _namedPackage = _calc.GetPropPackInstance(_propPackName);
                _namedPackageName = _propPackName;
            }
            return _namedPackage;
        }

        /// <summary>Returns the composition-weighted molar mass in kg/mol.</summary>
        private static double SumMolarMass(string[] compounds, double[] moleFractions)
        {
            double sumMW = 0;
            for (int i = 0; i < compounds.Length; i++)
            {
                var info = GetCompoundInfo(compounds[i]);
                if (info != null) sumMW += moleFractions[i] * info.MolarMassKgMol;
            }
            return sumMW > 0 ? sumMW : 0.029; // default to air MW
        }

        /// <summary>Computes any single-phase property at a given (T, P, composition).
        /// Returns NaN on failure. Property names: "density", "enthalpy", "entropy",
        /// "viscosity", "heatCapacityCp", "heatCapacityCv", "molecularweight", etc.</summary>
        public static double CalcProp(string prop, string phaseLabel, string basis,
            string[] compounds, double[] moleFractions,
            double temperatureK, double pressurePa)
        {
            if (!IsAvailable) return double.NaN;
            try
            {
                var arr = _flowsheetPackage != null
                    ? _calc.CalcProp(_flowsheetPackage, prop, basis, phaseLabel,
                        compounds, temperatureK, pressurePa, moleFractions)
                    : _calc.CalcProp(_propPackName, prop, basis, phaseLabel,
                        compounds, temperatureK, pressurePa, moleFractions);
                if (arr == null || arr.Length == 0) return double.NaN;
                if (arr[0] is double d) return d;
                return Convert.ToDouble(arr[0]);
            }
            catch
            {
                return double.NaN;
            }
        }
    }
}
