using DWSIM.Automation.FluentAPI;

namespace DWSIM.Validation.Tests.Thermodynamics
{
    /// <summary>LLE - Water and ethyl acetate at 25 C against the recommended solubilities of the IUPAC Solubility Data Series,
    /// vol. 48 (Hefter, 1989), tables 2 and 3: 0.0161 mole fraction of ester in the aqueous liquid (0.984 of water) and 0.138 of
    /// water in the organic liquid. The NRTL parameters were fitted to these tables, so the windows are narrow.</summary>
    internal static class T30_NRTL_WaterEthylAcetate_LLE
    {
        public static void Run() => LiquidLiquidSplitCase.Run("NRTL water/ethyl acetate LLE @ 298 K, 2 bar", PropertyPackages.NRTL,
            new[] { "Water", "Ethyl acetate" }, new[] { 0.5, 0.5 },
            298.15, 200000, 0.3, 0.982, 0.986, 0.128, 0.148);
    }
}
