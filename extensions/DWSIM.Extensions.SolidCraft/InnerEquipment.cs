//    Copyright 2026 Daniel Wagner O. de Medeiros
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
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DWSIM.Interfaces;
using DWSIM.Interfaces.Enums.GraphicObjects;

namespace DWSIM.Extensions.SolidCraft
{
    /// <summary>
    /// An item of equipment that a unit operation holds inside it, such as a relief valve, a knockout
    /// drum or a pump of a pipe network. The unit operation lists its items with a public method
    /// <c>CadEquipment()</c> that doesn't take arguments and returns an <see cref="IEnumerable"/> of these.
    /// The CAD tools find that method by reflection, as they find <c>BuildPlant3DModel()</c>, so the
    /// operation's assembly loads even when this extension is absent. Each item goes under the tag
    /// "operation tag" + " " + "item tag": its data sheet joins the flowsheet's data sheets, its
    /// drawing (when it has one) joins the general arrangement drawings, and its row joins the
    /// equipment lists.
    /// </summary>
    public sealed class InnerEquipment
    {
        /// <summary>The item's own tag inside the operation (PSV-101).</summary>
        public string Tag;

        /// <summary>What the item is, for the equipment list (Relief valve, Knockout drum...).</summary>
        public string Type;

        /// <summary>Its service, for the equipment list and the drawing's title.</summary>
        public string Description;

        /// <summary>The temperature (C) and the pressure (bar) at its inlet, for the equipment list; NaN when unknown.</summary>
        public double InletTemperature = double.NaN, InletPressure = double.NaN;

        /// <summary>Its data sheet, filled; null when it doesn't have one. The tools set its tag, number and source.</summary>
        public DataSheets.Sheet Sheet;

        /// <summary>
        /// Its shape for the general arrangement drawing, in mm about its own origin (the ground at
        /// zero), as the <see cref="EquipmentTemplates"/> make it; null when it doesn't have a drawing. A
        /// vertical or horizontal cylinder is drawn as a vessel; a pump or a compressor on its skid
        /// (<see cref="Machine"/>) is drawn as a machine. Its properties fill the drawing's data table.
        /// </summary>
        public EquipmentItem Shape;

        /// <summary>Pump, Compressor or Expander when <see cref="Shape"/> is a machine on its skid; null for a vessel.</summary>
        public ObjectType? Machine;

        /// <summary>The nozzles of <see cref="Shape"/>: where its lines meet it.</summary>
        public List<InnerNozzle> Nozzles = new List<InnerNozzle>();

        /// <summary>The name and the tag of the unit operation that holds the item; the tools set them.</summary>
        public string OwnerName, OwnerTag;

        /// <summary>The tag of the item in the documents of the flowsheet.</summary>
        public string FullTag => string.IsNullOrEmpty(OwnerTag) ? Tag : OwnerTag + " " + Tag;
    }

    /// <summary>A nozzle of an inner item: the line it takes and where it sits on the item.</summary>
    public sealed class InnerNozzle
    {
        /// <summary>The line's tag or the nozzle's service (inlet, vapour outlet...).</summary>
        public string Service;

        /// <summary>The nominal size as the documents write it (8").</summary>
        public string Size;

        /// <summary>The outside diameter of the line, mm.</summary>
        public double OuterDiameter;

        public bool Outlet;

        /// <summary>The temperature (K) and the pressure (Pa) of the line, for the design conditions on the drawing; zero when unknown.</summary>
        public double Temperature, Pressure;

        /// <summary>
        /// Where the nozzle sits, as a point on the item's flowsheet icon: 0 to 1 from the left (U) and
        /// from the top (V). (0.5, 0) is the top, (0, 0.5) the left side, (0.5, 1) the bottom.
        /// </summary>
        public double U, V;
    }

    /// <summary>
    /// A drawing that a unit operation makes of itself, such as the P&amp;ID of a relief network. The
    /// operation makes them with a public method <c>CadDrawings(string folder, string name)</c> that
    /// saves them in the folder, with the name at the start of each file, and returns an
    /// <see cref="IEnumerable"/> of these; the drawing set of the flowsheet and the documents of a
    /// plant system take them in.
    /// </summary>
    public sealed class OwnDrawing
    {
        /// <summary>The kind of drawing in the drawing list (P&amp;ID).</summary>
        public string Kind;

        /// <summary>What the drawing shows, for the drawing list.</summary>
        public string Subject;

        /// <summary>The files: the PDF, when the options save one, and the DXF.</summary>
        public string Pdf, Dxf;

        /// <summary>Why the drawing could not be made; null when it was.</summary>
        public string Error;
    }

    /// <summary>Finds the inner equipment of the flowsheet's unit operations.</summary>
    public static class InnerEquipmentSource
    {
        /// <summary>The name of the method a unit operation lists its inner equipment with.</summary>
        public const string MethodName = "CadEquipment";

        /// <summary>The inner equipment of one object; empty when it doesn't have any or its method fails (the reason goes to <paramref name="warnings"/>).</summary>
        public static List<InnerEquipment> Of(ISimulationObject obj, List<string> warnings = null)
        {
            var list = new List<InnerEquipment>();
            var method = obj?.GetType().GetMethod(MethodName, Type.EmptyTypes);
            if (method == null) return list;
            var tag = obj.GraphicObject?.Tag ?? obj.Name;
            try
            {
                if (method.Invoke(obj, null) is IEnumerable items)
                    foreach (var e in items.OfType<InnerEquipment>())
                    {
                        if (string.IsNullOrWhiteSpace(e.Tag)) continue;
                        e.OwnerName = obj.Name;
                        e.OwnerTag = tag;
                        if (e.Sheet != null)
                        {
                            e.Sheet.Tag = e.FullTag;
                            e.Sheet.Source = obj.Name;
                            e.Sheet.Owner = tag;
                            if (string.IsNullOrEmpty(e.Sheet.Number)) e.Sheet.Number = "DS-" + e.FullTag;
                        }
                        list.Add(e);
                    }
            }
            catch (Exception ex)
            {
                warnings?.Add(tag + ": its inner equipment was left out (" + (ex.InnerException?.Message ?? ex.Message) + ").");
            }
            return list;
        }

        /// <summary>The inner equipment of every object of the flowsheet, in the order of the objects' tags.</summary>
        public static List<InnerEquipment> Of(IFlowsheet fs, List<string> warnings = null)
        {
            if (fs == null) return new List<InnerEquipment>();
            return fs.SimulationObjects.Values.Where(o => o.GraphicObject != null).OrderBy(o => o.GraphicObject.Tag, StringComparer.OrdinalIgnoreCase)
                .SelectMany(o => Of(o, warnings)).ToList();
        }

        /// <summary>The name of the method a unit operation makes its own drawings with.</summary>
        public const string DrawingsMethodName = "CadDrawings";

        /// <summary>The objects that make drawings of their own, in the order of their tags.</summary>
        public static List<ISimulationObject> Drawers(IFlowsheet fs)
        {
            if (fs == null) return new List<ISimulationObject>();
            return fs.SimulationObjects.Values.Where(o => o.GraphicObject != null && o.GetType().GetMethod(DrawingsMethodName, new[] { typeof(string), typeof(string) }) != null)
                .OrderBy(o => o.GraphicObject.Tag, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>The drawings an object makes of itself in the folder; the ones that fail go to <paramref name="failed"/> with the reason.</summary>
        public static List<OwnDrawing> Drawings(ISimulationObject obj, string folder, string name, List<string> failed)
        {
            var list = new List<OwnDrawing>();
            var method = obj?.GetType().GetMethod(DrawingsMethodName, new[] { typeof(string), typeof(string) });
            if (method == null) return list;
            var tag = obj.GraphicObject?.Tag ?? obj.Name;
            try
            {
                if (method.Invoke(obj, new object[] { folder, name }) is IEnumerable drawings)
                    foreach (var d in drawings.OfType<OwnDrawing>())
                    {
                        if (d.Error != null) failed?.Add(tag + ": " + d.Error);
                        else if (d.Pdf != null || d.Dxf != null) list.Add(d);
                    }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { failed?.Add(tag + ": " + (ex.InnerException?.Message ?? ex.Message)); }
            return list;
        }

        /// <summary>
        /// The inner items with a drawing, each in a model of its own with stubs of its lines, so that
        /// the general arrangement drawing finds its nozzles; null for an item without a shape.
        /// </summary>
        internal static EquipmentItem Drawn(InnerEquipment e)
        {
            var item = e.Shape;
            if (item?.Envelope == null || item.Parts.Count == 0) return null;
            item.Name = e.OwnerName;
            item.Tag = e.FullTag;
            item.OwnerTag = e.OwnerTag;
            item.MachineType = e.Machine;
            if (string.IsNullOrEmpty(item.Description)) item.Description = e.Description;
            item.Origin = new Vec3(0, 0, 0);
            var model = new PlantModel { Name = e.FullTag };
            model.Equipment.Add(item);
            foreach (var n in e.Nozzles)
            {
                item.Envelope.Locate(n.U, n.V, out var at, out var dir);
                var od = n.OuterDiameter > 0 ? n.OuterDiameter : 60.3;
                var neck = Math.Max(150, 1.5 * od);
                var face = at + dir * neck;
                var run = new PipeRun { Tag = n.Service, Size = n.Size, OuterDiameter = od, Temperature = n.Temperature, Pressure = n.Pressure };
                if (n.Outlet) run.From = item.Tag; else run.To = item.Tag;
                run.Flanges.Add(Tuple.Create(face, dir));
                run.Path = new List<Vec3> { face, face + dir * Math.Max(800, 4 * od) };
                model.Pipes.Add(run);
            }
            item.OwnModel = model;
            return item;
        }
    }
}
