//    Copyright 2026 Daniel Wagner Oliveira de Medeiros
//
//    This file is part of DWSIM.
//
//    DWSIM is free software: you can redistribute it and/or modify
//    it under the terms of the GNU General Public License as published by
//    the Free Software Foundation, either version 3 of the License, or
//    (at your option) any later version.
//
//    DWSIM is distributed in the hope that it will be useful,
//    but WITHOUT ANY WARRANTY; without even the implied warranty of
//    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
//    GNU General Public License for more details.
//
//    You should have received a copy of the GNU General Public License
//    along with DWSIM.  If not, see <http://www.gnu.org/licenses/>.

using System.Globalization;
using System.Linq;
using DWSIM.Automation.DynamicRunner.Setup;
using DWSIM.Automation.DynamicRunner.Wizards;
using DWSIM.Automation.FluentAPI;
using DWSIM.GlobalSettings;
using DWSIM.Interfaces;
using Tank = DWSIM.UnitOperations.UnitOperations.Tank;
using Valve = DWSIM.UnitOperations.UnitOperations.Valve;
using NUnit.Framework;

namespace DWSIM.Engine.SmokeTests
{
    /// <summary>The Dynamics wizard without a window: the scan fills the steps, and Finish applies what the user ticked.</summary>
    [TestFixture]
    public class DynamicsSetupWizardTests
    {
        [OneTimeSetUp]
        public void Setup()
        {
            Settings.AutomationMode = true;
            Settings.InspectorEnabled = false;
            Settings.CultureInfo = "en";
        }

        /// <summary>A tank that drains through a valve, solved at steady state, without anything that dynamics needs.</summary>
        private static IFlowsheet SteadyState()
        {
            var fs = Flowsheet.Create("DynamicsWizardTest")
                .WithCompound("Water")
                .WithPropertyPackage(PropertyPackages.SteamTables);
            var feed = fs.AddMaterialStream("feed").At(25.Celsius(), 3.Atm()).WithMassFlow(1.0.KgPerSecond());
            var outlet = fs.AddMaterialStream("tank-outlet").At(25.Celsius(), 2.Atm());
            var product = fs.AddMaterialStream("product").At(25.Celsius(), 1.Atm());
            fs.AddTank("TK-01").ConnectFeed(feed, 0).ConnectProduct(outlet, 0);
            fs.AddValve("V-01").WithCalcMode(Valve.CalculationMode.OutletPressure).ConnectFeed(outlet, 0).ConnectProduct(product, 0);
            fs.AutoLayout();
            fs.Solve();
            return fs.Inner;
        }

        private static T Object<T>(IFlowsheet fs, string tag) where T : class =>
            fs.SimulationObjects.Values.First(o => o.GraphicObject.Tag == tag) as T;

        private static string Finish(DynamicsSetupWizard s, bool test = false)
        {
            ((WizardCheckField)s.Wizard.Field(DynamicsSetupWizard.RunTestId)).Value = test;
            return s.Wizard.FinishingAsync(null).GetAwaiter().GetResult();
        }

        [Test]
        public void ScanFillsTheStepsWithoutChangingTheSimulation()
        {
            var fs = SteadyState();
            var s = DynamicsSetupWizard.Create(fs);

            Assert.That(s.ScanError, Is.Null);
            Assert.That(s.Issues.Any(i => i.Severity == DynamicsIssueSeverity.Blocker), Is.True);
            var holdup = s.Wizard.Table(DynamicsSetupWizard.TableId(DynamicsIssueCategory.Holdup));
            Assert.That(holdup.Rows.Count, Is.GreaterThan(0));
            Assert.That(s.Wizard.Steps.First(st => st.Fields.Contains(holdup)).Visible(), Is.True);
            Assert.That(holdup.IsChecked(0, DynamicsSetupWizard.ApplyColumn), Is.True, "a change the wizard can make starts ticked");

            Assert.That(Object<Valve>(fs, "V-01").CalcMode, Is.EqualTo(Valve.CalculationMode.OutletPressure));
            Assert.That(fs.DynamicsManager.ScheduleList.Count, Is.Zero);
            Assert.That(s.Wizard.ShowsResult(), Is.False);
        }

        [Test]
        public void FinishAppliesTheTickedChangesAndShowsTheResult()
        {
            var fs = SteadyState();
            var s = DynamicsSetupWizard.Create(fs);
            Assert.That(Finish(s), Is.Null);

            Assert.That(s.AppliedChanges.Count, Is.GreaterThan(0));
            Assert.That(s.Failures, Is.Empty);
            Assert.That(s.Issues.Where(i => i.Severity == DynamicsIssueSeverity.Blocker), Is.Empty,
                string.Join(" | ", s.Issues.Where(i => i.Severity == DynamicsIssueSeverity.Blocker)));
            Assert.That(Object<Valve>(fs, "V-01").CalcMode, Is.Not.EqualTo(Valve.CalculationMode.OutletPressure));
            Assert.That(fs.DynamicsManager.ScheduleList.Count, Is.GreaterThan(0));
            Assert.That(s.Wizard.ShowsResult(), Is.True);
            var holdup = s.Wizard.Table(DynamicsSetupWizard.TableId(DynamicsIssueCategory.Holdup));
            Assert.That(s.Wizard.Steps.First(st => st.Fields.Contains(holdup)).Visible(), Is.True,
                "the step list of the result keeps the steps that the user went through");
            Assert.That(s.TestMessage, Is.Null, "the test runs only when the user asks for it");
        }

        [Test]
        public void UntickedChangesAreLeftAlone()
        {
            var fs = SteadyState();
            var s = DynamicsSetupWizard.Create(fs);
            s.Wizard.Table(DynamicsSetupWizard.TableId(DynamicsIssueCategory.Hydraulics)).CheckAll(DynamicsSetupWizard.ApplyColumn, false);
            Finish(s);

            Assert.That(Object<Valve>(fs, "V-01").CalcMode, Is.EqualTo(Valve.CalculationMode.OutletPressure));
            Assert.That(s.Issues.Any(i => i.Code == "VALVE_NO_KV" || i.Category == DynamicsIssueCategory.Hydraulics), Is.True);
        }

        [Test]
        public void ValueTheUserTypedWinsOverTheSuggestion()
        {
            var fs = SteadyState();
            var s = DynamicsSetupWizard.Create(fs);
            var t = s.Wizard.Table(DynamicsSetupWizard.TableId(DynamicsIssueCategory.Holdup));
            int row = t.Rows.FindIndex(r => (string)r[DynamicsSetupWizard.ObjectColumn] == "TK-01" && (string)r[DynamicsSetupWizard.UnitColumn] != "");
            Assert.That(row, Is.GreaterThanOrEqualTo(0));
            Assert.That(t.IsReadOnly(row, DynamicsSetupWizard.ValueColumn), Is.False);
            t.Rows[row][DynamicsSetupWizard.ValueColumn] = 12.5.ToString(CultureInfo.CurrentCulture);
            Finish(s);

            Assert.That(Object<Tank>(fs, "TK-01").Volume, Is.EqualTo(12.5).Within(1e-9));
        }

        [Test]
        public void TestRunsAfterFinishWhenTheUserAsksForIt()
        {
            var fs = SteadyState();
            var s = DynamicsSetupWizard.Create(fs);
            Finish(s, test: true);

            Assert.That(s.TestMessage, Is.Not.Null);
            Assert.That(s.TestPassed, Is.True, s.TestMessage);
            Assert.That(fs.DynamicMode, Is.False, "dynamic mode goes back to what it was");
        }
    }
}
