//    Flashes on a material stream that belongs to no flowsheet, the way the Excel add-in, the
//    CAPE-OPEN manager and the standalone thermodynamics library use the property packages.

using DWSIM.Thermodynamics.PropertyPackages;
using DWSIM.Thermodynamics.Streams;
using NUnit.Framework;

namespace DWSIM.Engine.SmokeTests
{
    [TestFixture]
    public class StandaloneStreamFlashTests
    {
        [OneTimeSetUp]
        public void Setup()
        {
            DWSIM.GlobalSettings.Settings.AutomationMode = true;
            DWSIM.GlobalSettings.Settings.InspectorEnabled = false;
            DWSIM.GlobalSettings.Settings.CultureInfo = "en";
        }

        /// <summary>
        /// Builds a stream of pure water on the package, with the calls that the Excel add-in makes.
        /// </summary>
        private static MaterialStream WaterStream(PropertyPackage pp, double temperature, double pressure)
        {
            var ms = new MaterialStream("", "");
            // The steam tables start with water already selected, and the other packages find it
            // among the available compounds.
            var water = pp._selectedcomps.TryGetValue("Water", out var selected) ? selected : pp._availablecomps["Water"];

            foreach (var phase in ms.Phases.Values)
            {
                phase.Compounds.Add("Water", new DWSIM.Thermodynamics.BaseClasses.Compound("Water", ""));
                phase.Compounds["Water"].ConstantProperties = water;
            }

            if (!pp._selectedcomps.ContainsKey("Water")) pp._selectedcomps.Add("Water", water);

            ms.SetOverallComposition(new[] { 1.0 });
            ms.Phases[0].Properties.temperature = temperature;
            ms.Phases[0].Properties.pressure = pressure;

            ms.SetPropertyPackageInstance(pp);
            pp.SetMaterial(ms);

            return ms;
        }

        /// <summary>
        /// A new stream follows the flowsheet's forced phase, and a stream that belongs to no
        /// flowsheet has none to follow. The steam tables read the flowsheet's option without
        /// checking that it was there, and every flash on such a stream threw a NullReferenceException.
        /// </summary>
        [TestCase(400.0, 1.0)]
        [TestCase(300.0, 0.0)]
        public void TheSteamTablesFlashAStreamOutsideAFlowsheet(double temperature, double vaporFraction)
        {
            var pp = new SteamTablesPropertyPackage(true);
            var ms = WaterStream(pp, temperature, 101325.0);

            pp.CalcEquilibrium(ms, "TP", "UNDEFINED");

            Assert.That(ms.Phases[2].Properties.molarfraction.GetValueOrDefault(), Is.EqualTo(vaporFraction).Within(1e-9));
        }

        /// <summary>
        /// The base package takes the same decision for every other package, so a cubic equation
        /// of state on the same stream is the check that the shared path is right too.
        /// </summary>
        [Test]
        public void PengRobinsonFlashesAStreamOutsideAFlowsheet()
        {
            var pp = new PengRobinsonPropertyPackage(true);
            var ms = WaterStream(pp, 400.0, 101325.0);

            pp.CalcEquilibrium(ms, "TP", "UNDEFINED");

            Assert.That(ms.Phases[2].Properties.molarfraction.GetValueOrDefault(), Is.EqualTo(1.0).Within(1e-9));
        }

        /// <summary>
        /// CapeBadArgumentException has a constructor that takes only the position of the argument,
        /// so the message alone went to that one, was converted to an integer and threw an
        /// InvalidCastException in its place.
        /// </summary>
        [Test]
        public void AnUnknownPackageNameSaysThatThePackageWasNotFound()
        {
            var ex = Assert.Throws<CapeOpen.CapeBadArgumentException>(
                () => PropertyPackageFactory.Create("A package that DWSIM doesn't have"));

            Assert.That(ex.Message, Is.EqualTo("Property Package not found."));
        }
    }
}
