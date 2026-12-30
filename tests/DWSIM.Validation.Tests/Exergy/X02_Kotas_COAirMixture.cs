using DWSIM.Automation.FluentAPI;
using DWSIM.Thermodynamics.Exergy;
using DWSIM.Validation.Tests.Framework;

namespace DWSIM.Validation.Tests.Exergy
{
    /// <summary>
    /// Physical exergy of a combustible mixture of 15 % CO and 85 % air (by mole) at 2.1 bar and
    /// 125 °C, with P0 = 1 bar and T0 = 25 °C.
    /// Source: T.J. Kotas, The Exergy Method of Thermal Plant Analysis, Krieger 1995 reprint,
    /// Example 2.8, p. 49-51: e_ph1 = 77.76 kJ/kg, from eq. 2.16 for a perfect gas with the mean
    /// cp = 1.013 kJ/(kg K) and R = 0.2885 kJ/(kg K) of the mixture.
    /// </summary>
    /// <remarks>
    /// DWSIM uses ideal gas heat capacities that vary with temperature instead of Kotas's mean
    /// value, so the comparison allows 2 %.
    /// </remarks>
    internal static class X02_Kotas_COAirMixture
    {
        public static void Run()
        {
            var fs = Flowsheet.Create("X02_Kotas_COAirMixture")
                .WithCompounds("Carbon monoxide", "Air")
                .WithPropertyPackage(PropertyPackages.Raoult);

            var s1 = fs.AddMaterialStream("mixture")
                .At(125.0.Celsius(), 2.1.Bar())
                .WithMolarFlow(1.0.MolPerSecond())
                .WithComposition(c => c.Mole("Carbon monoxide", 0.15).Mole("Air", 0.85));

            fs.Solve();

            var env = new ExergyReferenceEnvironment(298.15, 1.0e5);
            var e1 = StreamExergyCalculator.Calculate(s1.Object, env);

            new ResultTable("Kotas Example 2.8 - 15 % CO in air, 2.1 bar, 125 °C, T0 = 25 °C, P0 = 1 bar")
                .Row("Specific physical exergy", 77.76, e1.SpecificPhysical, 0.02, "kJ/kg")
                .PrintAndThrowIfFailed();
        }
    }
}
