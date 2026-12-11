//    Copy and paste of objects: the copy must come back as a selectable, deletable object.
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
using System.Linq;
using DWSIM.Automation.FluentAPI;
using DWSIM.FlowsheetBase;
using NUnit.Framework;
using FluentFlowsheet = DWSIM.Automation.FluentAPI.Flowsheet;

namespace DWSIM.Engine.SmokeTests
{
    /// <summary>
    /// PasteObjectsXml prefixes the graphic objects with a random key, but used to load the simulation objects
    /// with their original names. The copy was then registered under a name no graphic had: selecting it said
    /// "object not found" and deleting it raised KeyNotFoundException, and a save left an orphan graphic behind.
    /// </summary>
    [TestFixture]
    public class FlowsheetClipboardTests
    {
        [OneTimeSetUp]
        public void Setup()
        {
            DWSIM.GlobalSettings.Settings.AutomationMode = true;
            DWSIM.GlobalSettings.Settings.InspectorEnabled = false;
            DWSIM.GlobalSettings.Settings.CultureInfo = "en";
        }

        private static DWSIM.FlowsheetBase.FlowsheetBase NewFlowsheet()
        {
            var fs = FluentFlowsheet.Create("clipboard").WithCompound("Water")
                                              .WithPropertyPackage(PropertyPackages.SteamTables);
            return (DWSIM.FlowsheetBase.FlowsheetBase)fs.Inner;
        }

        private static string CopyOf(DWSIM.FlowsheetBase.FlowsheetBase fs, string tag)
        {
            var stream = fs.SimulationObjects.Values.Single(o => o.GraphicObject?.Tag == tag);
            return fs.GetObjectsXml(new[] { stream.Name });
        }

        [Test]
        public void PastedObjectIsRegisteredUnderItsGraphicName()
        {
            var fs = NewFlowsheet();
            fs.AddObject(DWSIM.Interfaces.Enums.GraphicObjects.ObjectType.MaterialStream, 50, 50, "FEED");

            var pasted = fs.PasteObjectsXml(CopyOf(fs, "FEED"));

            Assert.That(pasted, Has.Count.EqualTo(1), "one object was pasted");
            var copy = pasted[0];
            Assert.That(copy.Name, Is.EqualTo(copy.GraphicObject.Name),
                        "the simulation object and its graphic share the internal name");
            Assert.That(fs.SimulationObjects.ContainsKey(copy.GraphicObject.Name), Is.True,
                        "the copy can be looked up by the name the canvas uses");
        }

        [Test]
        public void PastedObjectCanBeDeleted()
        {
            var fs = NewFlowsheet();
            fs.AddObject(DWSIM.Interfaces.Enums.GraphicObjects.ObjectType.MaterialStream, 50, 50, "FEED");

            var copy = fs.PasteObjectsXml(CopyOf(fs, "FEED")).Single();

            Assert.DoesNotThrow(() => fs.DeleteSelectedObject(fs, EventArgs.Empty, copy.GraphicObject, false),
                                "deleting the pasted object uses the same lookup as the canvas");
            Assert.That(fs.SimulationObjects.ContainsKey(copy.GraphicObject.Name), Is.False);
        }

        [Test]
        public void PastingIntoTheSameFlowsheetAddsTheCopy()
        {
            var fs = NewFlowsheet();
            fs.AddObject(DWSIM.Interfaces.Enums.GraphicObjects.ObjectType.MaterialStream, 50, 50, "FEED");

            var copy = fs.PasteObjectsXml(CopyOf(fs, "FEED")).Single();

            Assert.That(fs.SimulationObjects.ContainsKey(copy.GraphicObject.Name), Is.True,
                        "the copy is not lost to the name of the original object");
            Assert.That(fs.SimulationObjects.Count, Is.EqualTo(2));
        }
    }
}
