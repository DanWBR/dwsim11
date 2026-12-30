using DWSIM.Automation.FluentAPI;
using DWSIM.Thermodynamics.Exergy;
using DWSIM.Validation.Tests.Framework;
using ExpMode = DWSIM.UnitOperations.UnitOperations.Expander;

namespace DWSIM.Validation.Tests.Exergy
{
    /// <summary>
    /// Exergy balance of an adiabatic air turbine that exhausts to the atmosphere, and the exergy of
    /// a heat flow.
    /// Source: T.J. Kotas, The Exergy Method of Thermal Plant Analysis, Krieger 1995 reprint.
    /// Example 4.1, p. 104-106: air at 0.033 kg/s expands from 3.5 bar and 303 K to 1 bar with an
    /// isentropic efficiency of 0.7127 (outlet 238 K); T0 = 283 K, P0 = 1 bar; W_x = 2.145 kW, turbine
    /// irreversibility I_A = 1.0871 kW, exergy lost with the exhaust E2 = 0.1325 kW, and rational
    /// efficiency of turbine and exhaust together psi = W_x / E1 = 0.6375 (eq. 4.21), and of the
    /// turbine alone psi = W_x / (E1 - E2) = 2.145 / (3.3646 - 0.1325) = 0.6637 (eq. 4.4).
    /// Example 2.1, p. 36-37: 500 MW of heat at 590 K and at 550 K with T0 = 290 K carry 254.2 MW and
    /// 236.4 MW of exergy.
    /// </summary>
    /// <remarks>
    /// The exhaust is marked as waste, so its exergy is the external loss of the turbine, and the
    /// efficiency with external losses of eq. 40 of Ghannadzadeh et al. (2012) equals Kotas's psi.
    /// Kotas uses a perfect gas with cp = 1.00 kJ/(kg K), so the turbine results are allowed 2 to 3 %
    /// as in case x03. The heat exergy is a formula check, allowed 0.1 %. The last two rows check
    /// that the study is saved with the flowsheet and that the report section builds its three tables
    /// (material streams, energy streams and unit operations).
    /// </remarks>
    internal static class X08_Kotas_TurbineBalance
    {
        public static void Run()
        {
            var fs = Flowsheet.Create("X08_Kotas_TurbineBalance")
                .WithCompound("Air")
                .WithPropertyPackage(PropertyPackages.Raoult);

            var feed = fs.AddMaterialStream("1")
                .At(303.0.Kelvin(), 3.5.Bar())
                .WithMassFlow(0.033.KgPerSecond())
                .SetCompoundMassFlow("Air", 0.033);

            var exhaust = fs.AddMaterialStream("2");
            var work = fs.AddEnergyStream("W");

            var turbine = fs.AddExpander("A")
                .WithProcessPath(ExpMode.ProcessPathType.Adiabatic)
                .WithOutletPressure(1.0.Bar())
                .WithAdiabaticEfficiencyPercent(71.27)
                .ConnectFeed(feed, 0)
                .ConnectProduct(exhaust, 0)
                .ConnectEnergyProduct(work, 0);

            fs.Solve();

            var study = new ExergyStudy { Environment = new ExergyReferenceEnvironment(283.0, 1.0e5) };
            study.StreamRoles[exhaust.Object.Name] = StreamRole.Waste;

            var result = ExergyBalanceCalculator.Calculate(fs.Inner, study);
            var a = result.Units.Find(u => u.Name == turbine.Object.Name);

            // The same turbine with the exhaust counted as useful: psi = W_x / (E1 - E2), eq. 4.4.
            var studyUseful = new ExergyStudy { Environment = new ExergyReferenceEnvironment(283.0, 1.0e5) };
            var aUseful = ExergyBalanceCalculator.Calculate(fs.Inner, studyUseful).Units.Find(u => u.Name == turbine.Object.Name);

            System.Console.WriteLine($"  outlet {exhaust.TemperatureK:0.0} K");

            // The study travels with the flowsheet, and the report section is built from it.
            study.Save(fs.Inner);
            var loaded = ExergyStudy.Load(fs.Inner);
            var section = new DWSIM.Reports.Sections.ExergySection();
            var document = new DWSIM.Reports.ReportDocument();
            section.Build(new DWSIM.Reports.ReportContext { Flowsheet = fs.Inner }, section.CreateDefaultEntry(fs.Inner), document);
            int tables = System.Linq.Enumerable.Count(document.Blocks, blk => blk is DWSIM.Reports.Table);

            new ResultTable("Kotas Example 4.1 (air turbine exhausting to the atmosphere) and Example 2.1 (heat)")
                .Row("W_x", 2.145, work.EnergyFlowKW, 0.02, "kW")
                .Row("I_A, exergy balance", 1.0871, a.Irreversibility, 0.03, "kW")
                .Row("I_A, Gouy-Stodola", 1.0871, a.IrreversibilityFromEntropy ?? double.NaN, 0.03, "kW")
                .Row("External loss, exhaust E2", 0.1325, a.ExternalLoss, 0.03, "kW")
                .Row("Eq. 40 efficiency, W_x / E1", 0.6375, a.EfficiencyWithExternalLosses, 0.02, "-")
                .Row("Rational psi, exhaust waste (4.21)", 0.6375, a.RationalEfficiency, 0.02, "-")
                .Row("Rational psi, exhaust useful (4.4)", 0.6637, aUseful.RationalEfficiency, 0.02, "-")
                .Row("Heat at 590 K (Ex. 2.1)", 254.2, ExergyBalanceCalculator.HeatExergy(500.0, 590.0, 290.0), 0.001, "MW")
                .Row("Heat at 550 K (Ex. 2.1)", 236.4, ExergyBalanceCalculator.HeatExergy(500.0, 550.0, 290.0), 0.001, "MW")
                .Row("Waste roles after saving and loading", 1.0, loaded?.StreamRoles.Count ?? 0, 0.0, "-")
                .Row("Tables in the report section", 3.0, tables, 0.0, "-")
                .PrintAndThrowIfFailed();
        }
    }
}
