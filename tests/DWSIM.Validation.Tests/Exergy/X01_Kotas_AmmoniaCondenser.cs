using DWSIM.Automation.FluentAPI;
using DWSIM.Thermodynamics.Exergy;
using DWSIM.Validation.Tests.Framework;

namespace DWSIM.Validation.Tests.Exergy
{
    /// <summary>
    /// Change in physical exergy of ammonia across a refrigeration condenser.
    /// Source: T.J. Kotas, The Exergy Method of Thermal Plant Analysis, Krieger 1995 reprint,
    /// Example 2.7, p. 49. Ammonia vapor at 0.05 kg/s, 11.67 bar and 80 °C leaves as saturated
    /// liquid at the same pressure; T0 = 298.15 K. Kotas takes h and s from tables:
    /// h1 = 1610.5, h2 = 323.1 kJ/kg; s1 = 5.417, s2 = 1.204 kJ/(kg K); E1 - E2 = 1.56 kW.
    /// </summary>
    /// <remarks>
    /// The exergy change is a small difference of two large terms: h1 - h2 = 1287.4 kJ/kg against
    /// T0 (s1 - s2) = 1256.1 kJ/kg, so a deviation of the property data is amplified about 40 times.
    /// The property differences are checked to 1 % and the exergy change to 10 %.
    /// </remarks>
    internal static class X01_Kotas_AmmoniaCondenser
    {
        public static void Run()
        {
            var fs = Flowsheet.Create("X01_Kotas_AmmoniaCondenser")
                .WithCompound("Ammonia")
                .WithPropertyPackage(PropertyPackages.CoolProp);

            var s1 = fs.AddMaterialStream("vapor in")
                .At(80.0.Celsius(), 11.67.Bar())
                .WithMassFlow(0.05.KgPerSecond())
                .SetCompoundMassFlow("Ammonia", 0.05);

            var s2 = fs.AddMaterialStream("liquid out")
                .WithPressure(11.67.Bar())
                .WithVaporFraction(0.0)
                .WithMassFlow(0.05.KgPerSecond())
                .SetCompoundMassFlow("Ammonia", 0.05);

            fs.Solve();

            var env = new ExergyReferenceEnvironment(298.15, 101325.0);
            var e1 = StreamExergyCalculator.Calculate(s1.Object, env);
            var e2 = StreamExergyCalculator.Calculate(s2.Object, env);

            double dh = s1.Object.GetMassEnthalpy() - s2.Object.GetMassEnthalpy();
            double ds = s1.Object.GetMassEntropy() - s2.Object.GetMassEntropy();

            new ResultTable("Kotas Example 2.7 - NH3 condenser, 11.67 bar, T0 = 298.15 K")
                .Row("h1 - h2", 1610.5 - 323.1, dh, 0.01, "kJ/kg")
                .Row("s1 - s2", 5.417 - 1.204, ds, 0.01, "kJ/kgK")
                .Row("E1 - E2", 1.56, e1.PhysicalRate - e2.PhysicalRate, 0.10, "kW")
                .PrintAndThrowIfFailed();
        }
    }
}
