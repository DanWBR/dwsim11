using System;
using System.Collections.Generic;

namespace DWSIM.Validation.Tests
{
    /// <summary>
    /// The cases of the open core. The suite of the Patreon repository compiles this file too, so
    /// that it runs them on the classic edition together with its own cases.
    /// </summary>
    internal static class CoreCases
    {
        // Cases that need a Plus unit operation live in DWSIM.Validation.Tests of the Patreon
        // repository, which carries the projects they depend on. The gaps in the numbering are those.
        public static readonly Dictionary<string, Action> All = new Dictionary<string, Action>(StringComparer.OrdinalIgnoreCase)
        {
            // Thermodynamics
            { "t01", Thermodynamics.T01_SteamTables_Density_Water25C.Run },
            { "t02", Thermodynamics.T02_SteamTables_SaturationT_1atm.Run },
            { "t03", Thermodynamics.T03_NRTL_EthanolWaterAzeotrope.Run },
            { "t04", Thermodynamics.T04_PR_MethaneIdealGasLimit.Run },
            { "t05", Thermodynamics.T05_SRK_PropaneVaporPressure.Run },
            { "t06", Thermodynamics.T06_PR78_NHeptaneDensity.Run },
            { "t07", Thermodynamics.T07_LKP_MethaneCompressibility.Run },
            { "t08", Thermodynamics.T08_UNIQUAC_EthanolWaterAzeotrope.Run },
            { "t09", Thermodynamics.T09_Wilson_MethanolWater.Run },
            { "t10", Thermodynamics.T10_UNIFAC_EthanolWaterAzeotrope.Run },
            { "t11", Thermodynamics.T11_ModUNIFAC_AcetoneWater.Run },
            { "t12", Thermodynamics.T12_Raoult_BenzeneToluene.Run },
            { "t13", Thermodynamics.T13_Seawater_Density.Run },
            { "t14", Thermodynamics.T14_PRSV2_MethanolVaporPressure.Run },
            { "t15", Thermodynamics.T15_GraysonStreed_HydrocarbonMix.Run },
            { "t16", Thermodynamics.T16_UNIFAC_LL_NHexaneWater.Run },
            { "t17", Thermodynamics.T17_PR_vs_SRK_NaturalGas.Run },
            { "t18", Thermodynamics.T18_ChaoSeader_HydrocarbonFlash.Run },
            { "t19", Thermodynamics.T19_ModUNIFAC_NIST_Toluene.Run },
            { "t20", Thermodynamics.T20_PR_NaturalGas_VLE5Comp.Run },
            { "t21", Thermodynamics.T21_SRK_AcidGas_VLE4Comp.Run },
            { "t22", Thermodynamics.T22_PR_WaterHydrocarbon_VLLE.Run },
            { "t23", Thermodynamics.T23_PR_WaterPentaneOctane_VLLE.Run },
            { "t24", Thermodynamics.T24_NRTL_WaterBenzeneAcetone_LLE.Run },
            { "t25", Thermodynamics.T25_UNIQUAC_WaterTolueneAcetone_LLE.Run },
            { "t26", Thermodynamics.T26_NRTL_XyleneCrystallization_SLE.Run },
            { "t27", Thermodynamics.T27_NRTL_WaterButanol_LLE.Run },
            { "t28", Thermodynamics.T28_UNIQUAC_WaterButanol_LLE.Run },
            { "t29", Thermodynamics.T29_UNIFAC_WaterButanol_LLE.Run },
            { "t30", Thermodynamics.T30_NRTL_WaterEthylAcetate_LLE.Run },
            { "t31", Thermodynamics.T31_NRTL_WaterMEK_LLE.Run },
            { "t32", Thermodynamics.T32_UNIQUAC_WaterButylAcetate_LLE.Run },
            { "t34", Thermodynamics.T34_PR_WaterDecane_LLE.Run },
            { "t35", Thermodynamics.T35_NRTL_FusionEnthalpyEntropy.Run },
            { "t36", Thermodynamics.T36_NRTL_CrystallizerPackageSolubility.Run },
            { "t37", Thermodynamics.T37_NRTL_SolidForms.Run },
            { "t38", Thermodynamics.T38_Air_BubbleDew_Lemmon2000.Run },
            // Unit ops basic
            { "u01", UnitOpsBasic.U01_Heater_WaterDuty.Run },
            { "u02", UnitOpsBasic.U02_Cooler_WaterDuty.Run },
            { "u03", UnitOpsBasic.U03_Pump_WaterPower.Run },
            { "u04", UnitOpsBasic.U04_HeatExchanger_DutyBalance.Run },
            { "u05", UnitOpsBasic.U05_Compressor_Isentropic.Run },
            { "u06", UnitOpsBasic.U06_Expander_Isentropic.Run },
            { "u07", UnitOpsBasic.U07_Valve_JouleThomson.Run },
            { "u08", UnitOpsBasic.U08_Splitter_Ratios.Run },
            // Unit ops advanced
            { "a01", UnitOpsAdvanced.A01_Distillation_EthanolWater.Run },
            { "a02", UnitOpsAdvanced.A02_ConvReactor_Stoichiometry.Run },
            { "a03", UnitOpsAdvanced.A03_EquilibriumReactor_WGS.Run },
            { "a04", UnitOpsAdvanced.A04_Mixer_EnergyBalance.Run },
            { "a05", UnitOpsAdvanced.A05_Gibbs_SteamReforming.Run },
            // Bioprocess
            { "b01", Bioprocess.B01_BioReactor_Monod.Run },
            { "b02", Bioprocess.B02_AnaerobicDigester_ADM1.Run },
            { "b03", Bioprocess.B03_Centrifuge_DiskStack.Run },
            { "b04", Bioprocess.B04_Chromatography_BindElute.Run },
            { "b05", Bioprocess.B05_CellLysis_HighPressure.Run },
            { "b06", Bioprocess.B06_CrossflowUF_Concentration.Run },
            { "b07", Bioprocess.B07_Crystallizer_Cooling.Run },
            { "b08", Bioprocess.B08_BiogasUpgrader_Amine.Run },
            { "b09", Bioprocess.B09_Pretreatment_DiluteAcid.Run },
            { "b10", Bioprocess.B10_CFBFastPyrolysis.Run },
            { "b11", Bioprocess.B11_ADM1_BSM2_Benchmark.Run },
            { "b12", Bioprocess.B12_ADM1_Souring_And_Balances.Run },
            { "b13", Bioprocess.B13_BioReactor_SulfurBalance.Run },
            { "b14", Bioprocess.B14_ADM1S_SulfateReduction.Run },
            { "z99", Bioprocess.Z99_AnaerobicDigesterBugfixCheck.Run },
            // Compounds
            { "c01", Compounds.C01_PseudoComponent_HeavyCut.Run },
            { "c02", Compounds.C02_CompoundFromJson.Run },
            // Exergy analysis
            { "x01", Exergy.X01_Kotas_AmmoniaCondenser.Run },
            { "x02", Exergy.X02_Kotas_COAirMixture.Run },
            { "x03", Exergy.X03_Kotas_AirTurbine.Run },
            { "x04", Exergy.X04_Kotas_R12Condenser.Run },
            { "x05", Exergy.X05_Hinderink_WaterCondensation.Run },
            { "x06", Exergy.X06_Hinderink_CombustionGas.Run },
            { "x07", Exergy.X07_Kotas_StandardChemicalExergy.Run },
            { "x08", Exergy.X08_Kotas_TurbineBalance.Run },
            // Property package configuration
            { "p01", PropertyPackageConfig.P01_PR_KijEffect.Run },
            { "p02", PropertyPackageConfig.P02_NRTL_BinaryEffect.Run },
            { "p03", PropertyPackageConfig.P03_FlashSettings.Run },
            // Full process flowsheets
            { "f01", Flowsheets.F01_RefrigerationCycle.Run },
            { "f02", Flowsheets.F02_EthanolPlant.Run },
            { "f03", Flowsheets.F03_NaturalGasProcessing.Run },
            { "f04", Flowsheets.F04_AmmoniaSynthesisLoop.Run },
            { "f06", Flowsheets.F06_LignocelluosicFermentation.Run },
            { "f07", Flowsheets.F07_DownstreamProcessing.Run },
            { "f08", Flowsheets.F08_BiogasUpgradingPlant.Run },
            { "f09", Flowsheets.F09_MicroalgaeCultivation.Run },
            { "f10", Flowsheets.F10_GreenHydrogenProduction.Run },
            { "f11", Flowsheets.F11_BenzeneTolueneDistillation.Run },
            { "f16", Flowsheets.F16_HydroelectricPower.Run },
            { "f18", Flowsheets.F18_AnaerobicDigesterADM1.Run },
            { "f19", Flowsheets.F19_BioReactorModes.Run },
            { "f20", Flowsheets.F20_CFBPyrolysisPlant.Run },
            { "f21", Flowsheets.F21_AnaerobicDigesterSulfur.Run },
            // Sample suite (runs last - loads every shipped flowsheet sample)
            { "s01", Samples.S01_AllSamples.Run },
        };
    }
}
