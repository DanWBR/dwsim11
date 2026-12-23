using DWSIM.Automation.FluentAPI;

namespace DWSIM.Validation.Tests.Thermodynamics
{
    /// <summary>LLE - Water and methyl ethyl ketone at 25 C against Wang et al. (2016), J. Chem. Thermodyn. 102:147 (NIST ThermoML):
    /// 0.9226 mole fraction of water in the aqueous liquid and 0.3164 in the organic liquid, with an uncertainty of 0.03, which is
    /// the window. The NRTL parameters were fitted to these data.</summary>
    internal static class T31_NRTL_WaterMEK_LLE
    {
        public static void Run() => LiquidLiquidSplitCase.Run("NRTL water/methyl ethyl ketone LLE @ 298 K, 2 bar", PropertyPackages.NRTL,
            new[] { "Water", "Methyl ethyl ketone" }, new[] { 0.6, 0.4 },
            298.15, 200000, 0.2, 0.8926, 0.9526, 0.2864, 0.3464);
    }
}
