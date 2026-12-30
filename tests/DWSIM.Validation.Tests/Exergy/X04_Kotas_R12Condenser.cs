using DWSIM.Automation.FluentAPI;
using DWSIM.Thermodynamics.Exergy;
using DWSIM.Validation.Tests.Framework;

namespace DWSIM.Validation.Tests.Exergy
{
    /// <summary>
    /// Exergy changes in a counterflow condenser where air cools refrigerant R12.
    /// Source: T.J. Kotas, The Exergy Method of Thermal Plant Analysis, Krieger 1995 reprint,
    /// Example 4.2, p. 135-137. R12 at 0.125 kg/s goes from 45 °C to 35 °C at 9.607 bar; air at
    /// 1.0 kg/s goes from 18 °C and 1.045 bar to 35 °C and 1.035 bar; T0 = 278 K. Kotas takes R12
    /// from tables (h1 = 207.05, h2 = 69.55 kJ/kg; s1 = 0.6945, s2 = 0.2559 kJ/(kg K), with the
    /// compressed liquid taken as saturated liquid) and air as a perfect gas with cp = 1.0 kJ/(kg K)
    /// and gamma = 1.4. Results: dE_R = 1.94662 kW and I = 1.4955 kW.
    /// </summary>
    /// <remarks>
    /// <para>The pressure P0 does not enter any of the results, because every row is a difference
    /// between two states of the same fluid; it is set to 1 atm.</para>
    /// <para>Both exergy changes are small differences of large terms (137.5 against 121.9 kJ/kg for
    /// R12, 17.0 against 16.5 kJ/kg for air), so the property differences are checked to 1 % and
    /// the exergy results to 10 %. The irreversibility comes from the exergy balance of the
    /// condenser, I = dE_R - dE_air; the heat lost to the environment leaves at T0, so it does
    /// not carry exergy out of the control region.</para>
    /// </remarks>
    internal static class X04_Kotas_R12Condenser
    {
        public static void Run()
        {
            var fsR = Flowsheet.Create("X04_Kotas_R12Condenser_R12")
                .WithCompound("R12")
                .WithPropertyPackage(PropertyPackages.CoolProp);

            var r1 = fsR.AddMaterialStream("R12 in")
                .At(45.0.Celsius(), 9.607.Bar())
                .WithMassFlow(0.125.KgPerSecond())
                .SetCompoundMassFlow("R12", 0.125);

            var r2 = fsR.AddMaterialStream("R12 out")
                .At(35.0.Celsius(), 9.607.Bar())
                .WithMassFlow(0.125.KgPerSecond())
                .SetCompoundMassFlow("R12", 0.125);

            fsR.Solve();

            var fsA = Flowsheet.Create("X04_Kotas_R12Condenser_Air")
                .WithCompound("Air")
                .WithPropertyPackage(PropertyPackages.Raoult);

            var a1 = fsA.AddMaterialStream("air in")
                .At(18.0.Celsius(), 1.045.Bar())
                .WithMassFlow(1.0.KgPerSecond())
                .SetCompoundMassFlow("Air", 1.0);

            var a2 = fsA.AddMaterialStream("air out")
                .At(35.0.Celsius(), 1.035.Bar())
                .WithMassFlow(1.0.KgPerSecond())
                .SetCompoundMassFlow("Air", 1.0);

            fsA.Solve();

            var env = new ExergyReferenceEnvironment(278.0, 101325.0);
            double dER = StreamExergyCalculator.Calculate(r1.Object, env).PhysicalRate
                       - StreamExergyCalculator.Calculate(r2.Object, env).PhysicalRate;
            double dEA = StreamExergyCalculator.Calculate(a2.Object, env).PhysicalRate
                       - StreamExergyCalculator.Calculate(a1.Object, env).PhysicalRate;

            double dh = r1.Object.GetMassEnthalpy() - r2.Object.GetMassEnthalpy();
            double ds = r1.Object.GetMassEntropy() - r2.Object.GetMassEntropy();

            new ResultTable("Kotas Example 4.2 - R12 condenser cooled by air, T0 = 278 K")
                .Row("R12 h1 - h2", 207.05 - 69.55, dh, 0.01, "kJ/kg")
                .Row("R12 s1 - s2", 0.6945 - 0.2559, ds, 0.01, "kJ/kgK")
                .Row("dE_R, R12 exergy drop", 1.94662, dER, 0.10, "kW")
                .Row("I = dE_R - dE_air", 1.4955, dER - dEA, 0.10, "kW")
                .PrintAndThrowIfFailed();
        }
    }
}
