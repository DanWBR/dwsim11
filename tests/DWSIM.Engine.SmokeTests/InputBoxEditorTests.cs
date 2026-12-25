//    The value box of an Input object.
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

using System;
using System.IO;
using System.Linq;
using DWSIM.Automation.FluentAPI;
using DWSIM.FlowsheetBase;
using DWSIM.Interfaces;
using DWSIM.Interfaces.Enums.GraphicObjects;
using DWSIM.UnitOperations.SpecialOps;
using DWSIM.UnitOperations.UnitOperations;
using NUnit.Framework;
using FluentFlowsheet = DWSIM.Automation.FluentAPI.Flowsheet;

namespace DWSIM.Engine.SmokeTests
{
    /// <summary>
    /// Clicking an Input object asks the UI host for its value box: the engine gives the graphic a
    /// delegate that calls <see cref="GraphicObjectControlPanelModeEditors.InputEditor"/> when the
    /// object is clicked. Two defects kept the Input box read-only in the Avalonia port: the setter
    /// called the host delegate while the object was being created or loaded instead of hooking the
    /// click, and no delegate was ever assigned by the port's host. The PID controller uses the same
    /// wiring and is checked here as well.
    /// </summary>
    [TestFixture]
    public class InputBoxEditorTests
    {
        [OneTimeSetUp]
        public void Setup()
        {
            DWSIM.GlobalSettings.Settings.AutomationMode = true;
            DWSIM.GlobalSettings.Settings.InspectorEnabled = false;
            DWSIM.GlobalSettings.Settings.CultureInfo = "en";
        }

        [TearDown]
        public void ClearHostEditors()
        {
            GraphicObjectControlPanelModeEditors.InputEditor = null;
            GraphicObjectControlPanelModeEditors.PIDEditor = null;
        }

        private static FluentFlowsheet NewFlowsheet(string title) =>
            FluentFlowsheet.Create(title)
                          .WithCompound("Water")
                          .WithPropertyPackage(PropertyPackages.SteamTables);

        private static T Add<T>(FluentFlowsheet flowsheet, ObjectType type, string tag)
            where T : class =>
            (T)flowsheet.AddUnitOperation(type, tag).Object;

        [Test]
        public void CreatingAnInputObjectDoesNotOpenItsEditor()
        {
            var opened = 0;
            GraphicObjectControlPanelModeEditors.InputEditor = (graphic, obj) => opened++;

            var input = Add<Input>(NewFlowsheet("input-create"), ObjectType.Input, "IN-1");

            Assert.That(input.GraphicObject.ControlPanelModeEditorDisplayDelegate, Is.Not.Null,
                "the graphic must be given the delegate that asks for the value box");
            Assert.That(opened, Is.Zero,
                "the value box must not open while the object is being created");
        }

        [Test]
        public void ClickingAnInputObjectAsksForTheEditor()
        {
            var opened = 0;
            ISimulationObject openedFor = null;
            GraphicObjectControlPanelModeEditors.InputEditor = (graphic, obj) =>
            {
                opened++;
                openedFor = obj;
            };

            var input = Add<Input>(NewFlowsheet("input-click"), ObjectType.Input, "IN-1");
            input.GraphicObject.DisplayControlPanelModeEditor();

            Assert.That(opened, Is.EqualTo(1), "the click asks for the value box once");
            Assert.That(openedFor, Is.SameAs(input), "the value box is opened for that object");
        }

        [Test]
        public void ClickingAPIDControllerAsksForTheEditor()
        {
            var opened = 0;
            ISimulationObject openedFor = null;
            GraphicObjectControlPanelModeEditors.PIDEditor = (graphic, obj) =>
            {
                opened++;
                openedFor = obj;
            };

            var pid = Add<PIDController>(NewFlowsheet("pid-click"), ObjectType.Controller_PID, "PID-1");
            pid.GraphicObject.DisplayControlPanelModeEditor();

            Assert.That(opened, Is.EqualTo(1), "the click asks for the controller's editor once");
            Assert.That(openedFor, Is.SameAs(pid));
        }

        [Test]
        public void AnInputLoadedFromAFileGetsTheEditorHookBack()
        {
            var flowsheet = NewFlowsheet("input-reload");
            Add<Input>(flowsheet, ObjectType.Input, "IN-1");

            var path = Path.Combine(
                Path.GetTempPath(), "dwsim-input-box-" + Guid.NewGuid().ToString("N") + ".dwxmz");
            try
            {
                flowsheet.Save(path, true);

                var input = FluentFlowsheet.Load(path).Inner.SimulationObjects.Values
                    .OfType<Input>()
                    .First();

                Assert.That(input.GraphicObject.ControlPanelModeEditorDisplayDelegate, Is.Not.Null,
                    "a loaded Input object must still ask for its value box when clicked");
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }
}
