using DWSIM.Automation.FluentAPI;
using DWSIM.Thermodynamics.Exergy;
using DWSIM.Validation.Tests.Framework;

namespace DWSIM.Validation.Tests.Exergy
{
    /// <summary>
    /// Total exergy of a stream of combustion products that partly condenses at the reference
    /// conditions.
    /// Source: A.P. Hinderink et al., Chemical Engineering Science 51 (1996) 4693-4700, Table 1 and
    /// p. 4697-4698. 1000 mol/s at 423.15 K and 101.325 kPa with mole fractions H2O 0.22, N2 0.75,
    /// CO2 0.02, NO 0.005 and CO 0.005, on Soave-Redlich-Kwong (Aspen Plus), with T0 = 25 °C,
    /// P0 = 101.325 kPa and the reference environment of Szargut et al. (1988). Published result:
    /// total exergy 3977 kW (3123 kW chemical, 2532 kW physical and -1678 kW of mixing).
    /// </summary>
    /// <remarks>
    /// <para>DWSIM splits the total in another way (physical exergy of the mixture plus chemical
    /// exergy of the mixture at T0 and P0), so only the total is compared, and the element table is
    /// Szargut's (1989), the one behind Hinderink's reference environment.</para>
    /// <para>The published total mixes two values of the Gibbs energy of condensation of water. The
    /// chemical part takes it from the Gibbs energies of formation, 8.59 kJ/mol (p. 4698). The
    /// physical part takes the enthalpy and entropy of pure water from SRK (Table 1), and those give
    /// G(vapor) - G(liquid) = (-242.1 + 298.15 x 0.04458) - (-289.2 + 298.15 x 0.17123) = 9.34 kJ/mol
    /// at T0. For the 0.2019 mol of liquid water per mole of stream at the reference conditions, the
    /// difference of 0.75 kJ/mol adds 151 kW to the total. A consistent calculation is therefore
    /// compared with 3977 - 151 = 3826 kW, and the remaining differences (the property packages of
    /// Aspen Plus and DWSIM, rounding) are allowed 2 %.</para>
    /// </remarks>
    internal static class X06_Hinderink_CombustionGas
    {
        public static void Run()
        {
            var fs = Flowsheet.Create("X06_Hinderink_CombustionGas")
                .WithCompounds("Water", "Nitrogen", "Carbon dioxide", "Nitric oxide", "Carbon monoxide")
                .WithPropertyPackage(PropertyPackages.SoaveRedlichKwong);

            var s = fs.AddMaterialStream("combustion gas")
                .At(423.15.Kelvin(), 101325.0.Pascal())
                .WithMolarFlow(1000.0.MolPerSecond())
                .WithComposition(c => c.Mole("Water", 0.22).Mole("Nitrogen", 0.75).Mole("Carbon dioxide", 0.02)
                                       .Mole("Nitric oxide", 0.005).Mole("Carbon monoxide", 0.005));

            fs.Solve();

            var env = new ExergyReferenceEnvironment { ElementTable = ElementExergyTableSource.Szargut1989 };
            var e = StreamExergyCalculator.Calculate(s.Object, env);

            double gVapor = -242.1 + 298.15 * 0.04458;
            double gLiquid = -289.2 + 298.15 * 0.17123;
            double inconsistency = 1000.0 * 0.2019 * ((gVapor - gLiquid) - 8.59);

            new ResultTable("Hinderink (1996) Table 1 - combustion gas, 423.15 K, 101.325 kPa, 1000 mol/s")
                .Row("Total exergy flow", 3977.0 - inconsistency, e.TotalRate, 0.02, "kW")
                .PrintAndThrowIfFailed();
        }
    }
}
