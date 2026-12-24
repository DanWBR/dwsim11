using DWSIM.Automation.FluentAPI;
using DWSIM.Validation.Tests.Framework;

namespace DWSIM.Validation.Tests.Thermodynamics
{
    /// <summary>Bubble and dew temperatures of dry air (N2 0.7812, O2 0.2096, Ar 0.0092) at 1 atm and
    /// 5.5 bar with GERG-2008, Peng-Robinson and Soave-Redlich-Kwong, against Lemmon, Jacobsen, Penoncello
    /// and Friend, J. Phys. Chem. Ref. Data 29 (2000) 331, doi:10.1063/1.1285884. The 1 atm bubble point is
    /// the normal boiling point of their Table 1; the other three temperatures are interpolated in ln p in
    /// their Table A1. They give the dew and bubble pressures within 1 %, which is about 0.09 K here.</summary>
    internal static class T38_Air_BubbleDew_Lemmon2000
    {
        private static readonly (double P, double Tbub, double Tdew)[] Reference =
        {
            (1.01325e5, 78.903, 81.723),
            (5.5e5, 97.399, 99.593),
        };

        public static void Run()
        {
            var table = new ResultTable("Dry air bubble and dew temperatures (Lemmon et al. 2000)");
            Check(table, "GERG-2008", PropertyPackages.GERG2008, 0.1);
            Check(table, "PR", PropertyPackages.PengRobinson, 0.1);
            Check(table, "SRK", PropertyPackages.SoaveRedlichKwong, 0.3);
            table.PrintAndThrowIfFailed();
        }

        private static void Check(ResultTable table, string label, string package, double tolK)
        {
            foreach (var (p, tbub, tdew) in Reference)
            {
                string at = p < 2e5 ? "1 atm" : "5.5 bar";
                double tb = Saturation(package, p, 0.0);
                double td = Saturation(package, p, 1.0);
                table.RowInRange($"{label} T_bubble at {at}", tbub - tolK, tbub + tolK, tb, "K");
                table.RowInRange($"{label} T_dew at {at}", tdew - tolK, tdew + tolK, td, "K");
            }
        }

        private static double Saturation(string package, double p, double vaporFraction)
        {
            var fs = Flowsheet.Create("T38_Air")
                .WithCompounds("Nitrogen", "Oxygen", "Argon")
                .WithPropertyPackage(package);

            var s = fs.AddMaterialStream("air")
                .WithPressure(p.Pascal())
                .WithVaporFraction(vaporFraction)
                .WithMolarFlow(1.0.MolPerSecond())
                .SetCompoundMolarFlow("Nitrogen", 0.7812)
                .SetCompoundMolarFlow("Oxygen", 0.2096)
                .SetCompoundMolarFlow("Argon", 0.0092);

            fs.Solve();
            return s.TemperatureK;
        }
    }
}
