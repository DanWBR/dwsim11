using DWSIM.Automation.FluentAPI;
using DWSIM.Thermodynamics.Exergy;
using DWSIM.Validation.Tests.Framework;

namespace DWSIM.Validation.Tests.Exergy
{
    /// <summary>
    /// Exergy of the inlet and outlet air of a small adiabatic air turbine.
    /// Source: T.J. Kotas, The Exergy Method of Thermal Plant Analysis, Krieger 1995 reprint,
    /// Example 4.1, p. 104-106. Air at 0.033 kg/s enters at 3.5 bar and 303 K and leaves at 1 bar
    /// and 238 K; T0 = 283 K, P0 = 1 bar. Kotas treats air as a perfect gas with cp = 1.00 kJ/(kg K)
    /// and gamma = 1.4, and finds W_MAX = E1 = 3.3646 kW and E2 = 0.1325 kW.
    /// </summary>
    /// <remarks>
    /// DWSIM's air has a temperature-dependent ideal gas heat capacity near 1.005 kJ/(kg K) and
    /// R = 0.287 kJ/(kg K), against Kotas's 1.00 and 0.2857. E1 is allowed 2 %. E2 is a small
    /// difference of two terms of about 45 kJ/kg, so it is allowed 3 %.
    /// </remarks>
    internal static class X03_Kotas_AirTurbine
    {
        public static void Run()
        {
            var fs = Flowsheet.Create("X03_Kotas_AirTurbine")
                .WithCompound("Air")
                .WithPropertyPackage(PropertyPackages.Raoult);

            var s1 = fs.AddMaterialStream("turbine inlet")
                .At(303.0.Kelvin(), 3.5.Bar())
                .WithMassFlow(0.033.KgPerSecond())
                .SetCompoundMassFlow("Air", 0.033);

            var s2 = fs.AddMaterialStream("turbine outlet")
                .At(238.0.Kelvin(), 1.0.Bar())
                .WithMassFlow(0.033.KgPerSecond())
                .SetCompoundMassFlow("Air", 0.033);

            fs.Solve();

            var env = new ExergyReferenceEnvironment(283.0, 1.0e5);
            var e1 = StreamExergyCalculator.Calculate(s1.Object, env);
            var e2 = StreamExergyCalculator.Calculate(s2.Object, env);

            new ResultTable("Kotas Example 4.1 - air turbine, T0 = 283 K, P0 = 1 bar")
                .Row("E1, inlet", 3.3646, e1.PhysicalRate, 0.02, "kW")
                .Row("E2, outlet", 0.1325, e2.PhysicalRate, 0.03, "kW")
                .PrintAndThrowIfFailed();
        }
    }
}
