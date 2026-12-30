using DWSIM.Automation.FluentAPI;
using DWSIM.Thermodynamics.Exergy;
using DWSIM.Validation.Tests.Framework;

namespace DWSIM.Validation.Tests.Exergy
{
    /// <summary>
    /// Standard chemical exergy of compounds from eq. 9 with Kotas's element table, against the
    /// compound values that Kotas tabulates, and his correction to another environment temperature.
    /// Source: T.J. Kotas, The Exergy Method of Thermal Plant Analysis, Krieger 1995 reprint:
    /// Table A.3 (CO 275 430, CO2 20 140, H2O gas 11 710, NH3 341 250 kJ/kmol), Table A.4 (CH4
    /// 836 510 kJ/kmol) and Example A.2 (CH4 at T0 = 283.15 K: 834 703 kJ/kmol from 836 420 kJ/kmol
    /// and an enthalpy of combustion of -802 300 kJ/kmol).
    /// </summary>
    /// <remarks>
    /// The compound values of Kotas come from Szargut's tables with Szargut's Gibbs energies of
    /// formation, and DWSIM uses those of its own compound database; data sets differ by about
    /// 0.3 kJ/mol. That is under 0.5 % of the large values and up to 3 % of the small ones (CO2 and
    /// water vapor), which are allowed 3 %. Example A.2 tests the correction formula alone and is
    /// allowed 0.01 %.
    /// </remarks>
    internal static class X07_Kotas_StandardChemicalExergy
    {
        public static void Run()
        {
            var fs = Flowsheet.Create("X07_Kotas_StandardChemicalExergy")
                .WithCompounds("Carbon monoxide", "Carbon dioxide", "Water", "Ammonia", "Methane")
                .WithPropertyPackage(PropertyPackages.PengRobinson);

            var table = ElementExergyTable.Get(ElementExergyTableSource.Kotas1995);

            double B0(string name) =>
                StandardChemicalExergy.OfCompound(fs.Inner.SelectedCompounds[name], table, 298.15).Value;

            new ResultTable("Kotas Tables A.3, A.4 and Example A.2 - standard chemical exergy")
                .Row("CO (Table A.3)", 275.430, B0("Carbon monoxide"), 0.005, "kJ/mol")
                .Row("NH3 (Table A.3)", 341.250, B0("Ammonia"), 0.005, "kJ/mol")
                .Row("CH4 (Table A.4)", 836.510, B0("Methane"), 0.005, "kJ/mol")
                .Row("CO2 (Table A.3)", 20.140, B0("Carbon dioxide"), 0.03, "kJ/mol")
                .Row("H2O gas (Table A.3)", 11.710, B0("Water"), 0.03, "kJ/mol")
                .Row("CH4 at 283.15 K (Ex. A.2)", 834.703, StandardChemicalExergy.CorrectToTemperature(836.420, 802.300, 283.15), 0.0001, "kJ/mol")
                .PrintAndThrowIfFailed();
        }
    }
}
