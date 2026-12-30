using DWSIM.Automation.FluentAPI;
using DWSIM.Thermodynamics.Exergy;
using DWSIM.Validation.Tests.Framework;

namespace DWSIM.Validation.Tests.Exergy
{
    /// <summary>
    /// Standard chemical exergy of water vapor and of liquid water at 298.15 K and 101.325 kPa.
    /// Sources: A.P. Hinderink et al., Chemical Engineering Science 51 (1996) 4693-4700, p. 4698:
    /// Ex0v = 9.49 kJ/mol, condensation term 8.59 kJ/mol and Ex0l = 0.90 kJ/mol; T.J. Kotas, The
    /// Exergy Method of Thermal Plant Analysis (1995 reprint), Table A.3: 11 710 kJ/kmol for the gas
    /// and 3 120 kJ/kmol for the liquid, a difference of 8 590 kJ/kmol.
    /// </summary>
    /// <remarks>
    /// <para>DWSIM takes the vapor value from eq. 9 with the element table of Rivero and Garfias
    /// (2006), and the liquid value from the fugacity of liquid water given by the property package
    /// (Raoult's law here, so the fugacity is the vapor pressure).</para>
    /// <para>The vapor value depends on the Gibbs energy of formation, which data sets give to about
    /// 0.1 kJ/mol, so it is allowed 1 %. The condensation term depends only on the vapor pressure,
    /// so it is allowed 1 %. The liquid value is their small difference, so it is allowed 10 %.</para>
    /// </remarks>
    internal static class X05_Hinderink_WaterCondensation
    {
        public static void Run()
        {
            var fs = Flowsheet.Create("X05_Hinderink_WaterCondensation")
                .WithCompound("Water")
                .WithPropertyPackage(PropertyPackages.Raoult);

            var w = fs.AddMaterialStream("liquid water")
                .At(298.15.Kelvin(), 101325.0.Pascal())
                .WithMolarFlow(1.0.MolPerSecond())
                .SetCompoundMolarFlow("Water", 1.0);

            fs.Solve();

            var env = new ExergyReferenceEnvironment();
            var table = ElementExergyTable.Get(ElementExergyTableSource.RiveroGarfias2006);
            var cp = w.Object.Phases[0].Compounds["Water"].ConstantProperties;
            double b0v = StandardChemicalExergy.OfCompound(cp, table, env.Temperature).Value;
            double bl = StreamExergyCalculator.Calculate(w.Object, env).MolarChemical;

            new ResultTable("Hinderink (1996) p. 4698 / Kotas Table A.3 - water at 298.15 K, 101.325 kPa")
                .Row("Ex0 of water vapor", 9.49, b0v, 0.01, "kJ/mol")
                .Row("Condensation, vs Hinderink", 8.59, b0v - bl, 0.01, "kJ/mol")
                .Row("Condensation, vs Kotas A.3", 11.710 - 3.120, b0v - bl, 0.01, "kJ/mol")
                .Row("Ex0 of liquid water", 0.90, bl, 0.10, "kJ/mol")
                .PrintAndThrowIfFailed();
        }
    }
}
