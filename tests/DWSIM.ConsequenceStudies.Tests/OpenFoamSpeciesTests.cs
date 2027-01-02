using System;
using System.IO;
using System.Linq;
using DWSIM.ConsequenceStudies.Core;
using DWSIM.ConsequenceStudies.Models;
using NUnit.Framework;

namespace DWSIM.ConsequenceStudies.Tests
{
    /// <summary>
    /// The released gas in an OpenFOAM case: a gas that is neither methane nor SF6 is declared as the species GAS with
    /// its own molar mass, heat capacity and viscosity, fitted to DWSIM's data, instead of being injected as methane.
    /// </summary>
    [TestFixture, NonParallelizable]
    public class OpenFoamSpeciesTests
    {
        const double R = 8.314462618;

        [Test]
        public void TheFitReproducesDwsimsDataOfCarbonDioxide()
        {
            Assert.That(DwsimThermo.Initialize(), Is.True, DwsimThermo.LastError);
            DwsimThermo.SetPropertyPackage("Peng-Robinson 1978 (PR78)");
            var gas = new GasProperties { Name = "Carbon dioxide", MolarMass = 0.0440095 };
            var s = OpenFoamSpecies.ForGas(gas);
            TestContext.WriteLine(s.Source);
            Assert.That(s.Source, Does.Contain("from DWSIM"));
            var cprops = DwsimThermo.CoreCalculator.AvailableCompounds["Carbon dioxide"];
            Assert.That(s.MolWeightGPerMol, Is.EqualTo(cprops.Molar_Weight).Within(1e-9));
            var pp = DwsimThermo.CreatePropertyPackageInstance();
            double m = cprops.Molar_Weight / 1000.0;
            for (double T = 200; T <= 1000; T += 50)
            {
                double cpDwsim = pp.AUX_CPi(cprops, T) * 1000.0 * m / R;
                Assert.That(s.CpOverR(T), Is.EqualTo(cpDwsim).Within(0.5).Percent, "cp/R at " + T + " K");
            }
            for (double T = 250; T <= 700; T += 50)
                Assert.That(s.Viscosity(T), Is.EqualTo(pp.AUX_VAPVISCi(cprops, T)).Within(2).Percent, "viscosity at " + T + " K");
        }

        [Test]
        public void AGasOutsideTheDatabasesKeepsItsOwnHeatCapacity()
        {
            var gas = new GasProperties { Name = "My refinery gas", MolarMass = 0.022, SpecificHeatJPerKgK = 1900 };
            var s = OpenFoamSpecies.ForGas(gas);
            Assert.That(s.MolWeightGPerMol, Is.EqualTo(22.0).Within(1e-9));
            Assert.That(s.CpOverR(300) * R / 0.022, Is.EqualTo(gas.EffectiveSpecificHeatJPerKgK).Within(1e-6).Percent);
        }

        [Test]
        public void TheSpeciesOfASourceFollowsItsGas()
        {
            Assert.That(OpenFoamCaseGenerator.ResolveOpenFoamSpecies(new ReleaseSource3D { Gas = new GasProperties { Name = "Methane" } }), Is.EqualTo("CH4"));
            Assert.That(OpenFoamCaseGenerator.ResolveOpenFoamSpecies(new ReleaseSource3D { Gas = new GasProperties { Name = "LNG" } }), Is.EqualTo("CH4"));
            Assert.That(OpenFoamCaseGenerator.ResolveOpenFoamSpecies(new ReleaseSource3D { Gas = new GasProperties { Name = "SF6" } }), Is.EqualTo("SF6"));
            Assert.That(OpenFoamCaseGenerator.ResolveOpenFoamSpecies(new ReleaseSource3D { Gas = new GasProperties { Name = "Carbon dioxide" } }), Is.EqualTo(OpenFoamSpecies.ReleasedGas));
            Assert.That(OpenFoamCaseGenerator.ResolveOpenFoamSpecies(new ReleaseSource3D { Gas = new GasProperties { Name = "Propane" } }), Is.EqualTo(OpenFoamSpecies.ReleasedGas));
        }

        [Test]
        public void ACarbonDioxideCaseDeclaresItsGas()
        {
            Assert.That(DwsimThermo.Initialize(), Is.True, DwsimThermo.LastError);
            var dir = Path.Combine(Path.GetTempPath(), "cs_openfoam_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                var scenario = new DispersionScenario { GridResolution = 20, DomainSizeM = 50, SimulationDurationS = 10 };
                scenario.Sources.Add(new ReleaseSource3D { Gas = new GasProperties { Name = "Carbon dioxide", MolarMass = 0.0440095, SpecificHeatJPerKgK = 850 } });
                var config = new CfdConfiguration { WorkingDirectory = dir };
                string caseDir = OpenFoamCaseGenerator.GenerateRhoReactingBuoyantFoam(scenario, config);
                string reactions = File.ReadAllText(Path.Combine(caseDir, "constant", "reactions"));
                string thermo = File.ReadAllText(Path.Combine(caseDir, "constant", "thermo.compressibleGas"));
                Assert.That(reactions.Replace("\r", ""), Does.Contain("    GAS\n"));
                Assert.That(thermo.Replace("\r", ""), Does.Contain("GAS\n{\n    specie { molWeight 44.0095; }"));
                Assert.That(File.Exists(Path.Combine(caseDir, "0", "GAS")), Is.True, "the field of the released gas");
                string schemes = File.ReadAllText(Path.Combine(caseDir, "system", "fvSchemes"));
                Assert.That(schemes, Does.Contain("GAS upwind;"));
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }
    }
}
