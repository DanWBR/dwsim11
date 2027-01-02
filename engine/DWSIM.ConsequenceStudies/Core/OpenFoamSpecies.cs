using System;
using System.Globalization;
using System.Linq;
using System.Text;
using DWSIM.ConsequenceStudies.Models;

namespace DWSIM.ConsequenceStudies.Core
{
    /// <summary>
    /// The thermophysical entry of the released gas in an OpenFOAM reacting case (the species "GAS"): molar mass,
    /// JANAF polynomial of the ideal-gas heat capacity and Sutherland coefficients of the viscosity. For a compound
    /// of DWSIM's databases they are fitted to DWSIM's ideal-gas heat capacity and low-pressure vapor viscosity;
    /// for any other gas the heat capacity is the gas's own constant value and the viscosity that of nitrogen.
    /// </summary>
    public sealed class OpenFoamSpecies
    {
        /// <summary>The species name the case declares for the released gas.</summary>
        public const string ReleasedGas = "GAS";

        /// <summary>The fit range of the heat capacity, K (the cases limit the temperature to 200 to 1000 K).</summary>
        public const double TLow = 200.0, TCommon = 1000.0, THigh = 5000.0;

        const double R = 8.314462618; // J/(mol K)

        public string Name = ReleasedGas;
        public double MolWeightGPerMol;
        /// <summary>a1..a7 of the JANAF polynomial, cp/R = a1 + a2 T + a3 T^2 + a4 T^3 + a5 T^4 (the same set for both ranges).</summary>
        public double[] Coefficients = new double[7];
        public double SutherlandAs, SutherlandTs;
        /// <summary>Where the data came from, for the case log.</summary>
        public string Source = "";

        /// <summary>cp/R of the polynomial at T.</summary>
        public double CpOverR(double T)
        {
            var a = Coefficients;
            return a[0] + T * (a[1] + T * (a[2] + T * (a[3] + T * a[4])));
        }

        /// <summary>Viscosity of the Sutherland law at T, Pa s.</summary>
        public double Viscosity(double T) => SutherlandAs * Math.Sqrt(T) / (1.0 + SutherlandTs / T);

        /// <summary>The entry of the species for thermo.compressibleGas.</summary>
        public string ThermoEntry()
        {
            var ci = CultureInfo.InvariantCulture;
            string coeffs = string.Join(" ", Coefficients.Select(c => c.ToString("G10", ci)));
            var sb = new StringBuilder();
            sb.Append(Name).Append("\n{\n");
            sb.Append("    specie { molWeight ").Append(MolWeightGPerMol.ToString("G8", ci)).Append("; }\n");
            sb.Append("    thermodynamics { Tlow ").Append(TLow.ToString(ci)).Append("; Thigh ").Append(THigh.ToString(ci))
              .Append("; Tcommon ").Append(TCommon.ToString(ci)).Append(";\n");
            sb.Append("        highCpCoeffs (").Append(coeffs).Append(");\n");
            sb.Append("        lowCpCoeffs  (").Append(coeffs).Append("); }\n");
            sb.Append("    transport { As ").Append(SutherlandAs.ToString("G8", ci)).Append("; Ts ").Append(SutherlandTs.ToString("G8", ci)).Append("; }\n");
            sb.Append("}\n\n");
            return sb.ToString();
        }

        /// <summary>The entry of a released gas, from DWSIM's data when its name is a compound of the databases.</summary>
        public static OpenFoamSpecies ForGas(GasProperties gas)
        {
            var s = new OpenFoamSpecies();
            double m = gas != null && gas.MolarMass > 0 ? gas.MolarMass : 0.029; // kg/mol
            s.MolWeightGPerMol = m * 1000.0;

            if (gas != null && FitFromDwsim(gas.Name, s)) return s;

            // not a compound of DWSIM's databases: the gas's own constant heat capacity, nitrogen's viscosity
            double cp = gas != null && gas.EffectiveSpecificHeatJPerKgK > 0 ? gas.EffectiveSpecificHeatJPerKgK : 1005.0;
            s.Coefficients = new[] { cp * m / R, 0, 0, 0, 0, 0, 0 };
            SetReferenceConstants(s.Coefficients);
            s.SutherlandAs = 1.4792e-06;
            s.SutherlandTs = 116;
            s.Source = string.Format(CultureInfo.InvariantCulture,
                "constant cp {0:F1} J/(kg K) of the gas; viscosity of nitrogen (the gas isn't a compound of DWSIM's databases)", cp);
            return s;
        }

        /// <summary>Fits the polynomial and the Sutherland law to DWSIM's data of the compound; false when it isn't in the databases.</summary>
        static bool FitFromDwsim(string compound, OpenFoamSpecies s)
        {
            if (string.IsNullOrWhiteSpace(compound) || !DwsimThermo.Initialize()) return false;
            var calc = DwsimThermo.CoreCalculator;
            if (calc == null || !calc.AvailableCompounds.TryGetValue(compound, out var cprops)) return false;
            var pp = DwsimThermo.CreatePropertyPackageInstance();
            if (pp == null) return false;
            try
            {
                double m = cprops.Molar_Weight / 1000.0; // kg/mol
                s.MolWeightGPerMol = cprops.Molar_Weight;

                // cp/R on 200 to 1000 K, every 20 K; DWSIM gives the ideal-gas cp in kJ/(kg K)
                var ts = Enumerable.Range(0, 41).Select(i => TLow + 20.0 * i).ToArray();
                var y = ts.Select(T => pp.AUX_CPi(cprops, T) * 1000.0 * m / R).ToArray();
                var a = LeastSquares(ts, y, 5);
                Array.Copy(a, s.Coefficients, 5);
                SetReferenceConstants(s.Coefficients);

                // Sutherland: sqrt(T)/mu = 1/As + (Ts/As)(1/T), on 250 to 700 K
                var tv = Enumerable.Range(0, 10).Select(i => 250.0 + 50.0 * i).ToArray();
                var xs = tv.Select(T => 1.0 / T).ToArray();
                var ys = tv.Select(T => Math.Sqrt(T) / pp.AUX_VAPVISCi(cprops, T)).ToArray();
                var line = LeastSquares(xs, ys, 2);
                s.SutherlandAs = 1.0 / line[0];
                s.SutherlandTs = line[1] * s.SutherlandAs;
                s.Source = "ideal-gas cp and low-pressure vapor viscosity of " + compound + " from DWSIM";
                return s.SutherlandAs > 0 && s.SutherlandTs > 0 && y.All(v => v > 0);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>a6 and a7 so that the enthalpy and the entropy are zero at 298.15 K (the cases don't react).</summary>
        static void SetReferenceConstants(double[] a)
        {
            const double T = 298.15;
            a[5] = -(a[0] * T + a[1] * T * T / 2 + a[2] * Math.Pow(T, 3) / 3 + a[3] * Math.Pow(T, 4) / 4 + a[4] * Math.Pow(T, 5) / 5);
            a[6] = -(a[0] * Math.Log(T) + a[1] * T + a[2] * T * T / 2 + a[3] * Math.Pow(T, 3) / 3 + a[4] * Math.Pow(T, 4) / 4);
        }

        /// <summary>Polynomial least squares of degree n - 1, by the normal equations on T scaled to order one.</summary>
        static double[] LeastSquares(double[] x, double[] y, int n)
        {
            double scale = x.Max(v => Math.Abs(v));
            var A = new double[n, n];
            var b = new double[n];
            for (int k = 0; k < x.Length; k++)
            {
                double xs = x[k] / scale;
                var p = new double[n];
                p[0] = 1;
                for (int i = 1; i < n; i++) p[i] = p[i - 1] * xs;
                for (int i = 0; i < n; i++)
                {
                    b[i] += p[i] * y[k];
                    for (int j = 0; j < n; j++) A[i, j] += p[i] * p[j];
                }
            }
            // Gaussian elimination with partial pivoting
            for (int c = 0; c < n; c++)
            {
                int piv = c;
                for (int r = c + 1; r < n; r++) if (Math.Abs(A[r, c]) > Math.Abs(A[piv, c])) piv = r;
                for (int j = 0; j < n; j++) { var t = A[c, j]; A[c, j] = A[piv, j]; A[piv, j] = t; }
                { var t = b[c]; b[c] = b[piv]; b[piv] = t; }
                for (int r = c + 1; r < n; r++)
                {
                    double f = A[r, c] / A[c, c];
                    for (int j = c; j < n; j++) A[r, j] -= f * A[c, j];
                    b[r] -= f * b[c];
                }
            }
            var sol = new double[n];
            for (int r = n - 1; r >= 0; r--)
            {
                double acc = b[r];
                for (int j = r + 1; j < n; j++) acc -= A[r, j] * sol[j];
                sol[r] = acc / A[r, r];
            }
            // back to the unscaled variable
            for (int i = 0; i < n; i++) sol[i] /= Math.Pow(scale, i);
            return sol;
        }
    }
}
