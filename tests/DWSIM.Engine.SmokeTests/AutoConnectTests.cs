//    Auto connect of the blocks and streams that the user adds to the flowsheet.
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

using System.Linq;
using DWSIM.Interfaces;
using DWSIM.Interfaces.Enums.GraphicObjects;
using NUnit.Framework;
using FluentFlowsheet = DWSIM.Automation.FluentAPI.Flowsheet;

namespace DWSIM.Engine.SmokeTests
{
    /// <summary>
    /// When the user adds a block with the option AddObjectsWithStreams set to Yes, the block gets a new stream on
    /// each main port, read from its connectors. Ports marked "(Optional)" stay free. In the smart mode the block
    /// takes the free streams nearby first, and a new stream connects to the blocks beside it.
    /// </summary>
    [TestFixture]
    public class AutoConnectTests
    {
        [OneTimeSetUp]
        public void Setup()
        {
            DWSIM.GlobalSettings.Settings.AutomationMode = true;
            DWSIM.GlobalSettings.Settings.InspectorEnabled = false;
            DWSIM.GlobalSettings.Settings.CultureInfo = "en";
        }

        private static DWSIM.FlowsheetBase.FlowsheetBase NewFlowsheet(int mode)
        {
            var fs = FluentFlowsheet.Create("AutoConnect").WithCompound("Water")
                .WithPropertyPackage(DWSIM.Automation.FluentAPI.PropertyPackages.SteamTables);
            var fb = (DWSIM.FlowsheetBase.FlowsheetBase)fs.Inner;
            fb.FlowsheetOptions.AddObjectsWithStreams = mode;
            return fb;
        }

        private static IGraphicObject Add(DWSIM.FlowsheetBase.FlowsheetBase fb, ObjectType type, int x, int y)
            => fb.SimulationObjects[fb.AddObjectToSurface(type, x, y, "", "", null, true)].GraphicObject;

        private static int Streams(DWSIM.FlowsheetBase.FlowsheetBase fb, ObjectType type)
            => fb.SimulationObjects.Values.Count(o => o.GraphicObject.ObjectType == type);

        private static int Attached(System.Collections.Generic.IEnumerable<IConnectionPoint> ports)
            => ports.Count(p => p.IsAttached);

        [TestCase(ObjectType.Heater, 2, 1)]
        [TestCase(ObjectType.Pump, 2, 1)]
        [TestCase(ObjectType.NodeIn, 3, 0)]
        [TestCase(ObjectType.Vessel, 3, 0)]
        [TestCase(ObjectType.HeatExchanger, 4, 0)]
        [TestCase(ObjectType.DistillationColumn, 3, 2)]
        public void YesPutsANewStreamOnEachMainPort(ObjectType type, int material, int energy)
        {
            var fb = NewFlowsheet(1);
            var block = Add(fb, type, 400, 300);
            Assert.That(Streams(fb, ObjectType.MaterialStream), Is.EqualTo(material), "material streams");
            Assert.That(Streams(fb, ObjectType.EnergyStream), Is.EqualTo(energy), "energy streams");
            var ports = block.InputConnectors.Concat(block.OutputConnectors).ToList();
            if (block.EnergyConnector != null && block.EnergyConnector.Active) ports.Add(block.EnergyConnector);
            Assert.That(Attached(ports), Is.EqualTo(material + energy), "every new stream is connected");
        }

        [Test]
        public void OptionalPortsStayFree()
        {
            var fb = NewFlowsheet(1);
            var cstr = Add(fb, ObjectType.RCT_CSTR, 400, 300);
            foreach (var p in cstr.InputConnectors.Concat(cstr.OutputConnectors))
            {
                bool optional = p.ConnectorName != null && p.ConnectorName.Contains("(Optional)");
                if (optional) Assert.That(p.IsAttached, Is.False, p.ConnectorName);
            }
            Assert.That(cstr.InputConnectors[0].IsAttached && cstr.OutputConnectors[0].IsAttached, Is.True);
        }

        [Test]
        public void NoLeavesTheBlockAsItIs()
        {
            var fb = NewFlowsheet(0);
            Add(fb, ObjectType.Heater, 400, 300);
            Assert.That(fb.SimulationObjects.Count, Is.EqualTo(1));
        }

        [Test]
        public void SmartTakesTheFreeStreamsNearby()
        {
            var fb = NewFlowsheet(2);
            var feed = fb.SimulationObjects[fb.AddObjectToSurface(ObjectType.MaterialStream, 300, 300, "", "", null, false)].GraphicObject;
            var product = fb.SimulationObjects[fb.AddObjectToSurface(ObjectType.MaterialStream, 520, 300, "", "", null, false)].GraphicObject;
            var cooler = Add(fb, ObjectType.Cooler, 400, 290);
            Assert.That(cooler.InputConnectors[0].AttachedConnector?.AttachedFrom, Is.SameAs(feed));
            Assert.That(cooler.OutputConnectors[0].AttachedConnector?.AttachedTo, Is.SameAs(product));
            Assert.That(Streams(fb, ObjectType.MaterialStream), Is.EqualTo(2), "doesn't add a material stream");
            Assert.That(Streams(fb, ObjectType.EnergyStream), Is.EqualTo(1), "adds the duty stream");
        }

        [Test]
        public void SmartConnectsANewStreamToTheBlocksBesideIt()
        {
            var fb = NewFlowsheet(0);
            var pump = Add(fb, ObjectType.Pump, 300, 300);
            var valve = Add(fb, ObjectType.Valve, 550, 300);
            fb.FlowsheetOptions.AddObjectsWithStreams = 2;
            var s = fb.SimulationObjects[fb.AddObjectToSurface(ObjectType.MaterialStream, 440, 305, "", "", null, true)].GraphicObject;
            Assert.That(s.InputConnectors[0].AttachedConnector?.AttachedFrom, Is.SameAs(pump));
            Assert.That(s.OutputConnectors[0].AttachedConnector?.AttachedTo, Is.SameAs(valve));
        }
    }
}
