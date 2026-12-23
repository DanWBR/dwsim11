using DWSIM.Automation.FluentAPI;

namespace DWSIM.Validation.Tests.Thermodynamics
{
    /// <summary>LLE - Water and n-butyl acetate at 25 C. The IUPAC Solubility Data Series, vol. 48 (Hefter, 1989), tables 2 and 3,
    /// gives 0.0011 mole fraction of ester in the aqueous liquid (0.9989 of water) and, as a tentative value, 0.075 of water in the
    /// organic liquid. The UNIQUAC parameters of the database come from vapour-liquid data and give 0.102.</summary>
    internal static class T32_UNIQUAC_WaterButylAcetate_LLE
    {
        public static void Run() => LiquidLiquidSplitCase.Run("UNIQUAC water/n-butyl acetate LLE @ 298 K, 2 bar", PropertyPackages.UNIQUAC,
            new[] { "Water", "N-butyl acetate" }, new[] { 0.5, 0.5 },
            298.15, 200000, 0.3, 0.998, 1.0, 0.05, 0.12);
    }
}
