using Avalonia.Controls;
using DWSIM.Interfaces.Enums;
using DWSIM.UI.Shared.Avalonia;
using StorageSphere = DWSIM.UnitOperations.UnitOperations.StorageSphere;

namespace DWSIM.UI.Desktop.Editors
{

    /// <summary>
    /// The editor of the pressurized storage sphere: the geometry and the content (diameter, fill level, storage
    /// temperature, vapor draw), the design and relief data, the filling limit, the fire protection and the supports,
    /// and the content that the calculation finds.
    /// </summary>
    public static class StorageSphereEditor
    {

        public static Control Build(StorageSphere sphere)
        {
            var nf = sphere.GetFlowsheet().FlowsheetOptions.NumberFormat;

            return UnitOpEditor.Build(sphere, panel =>
            {
                panel.CreateAndAddValueUnitRow(sphere, "Sphere Diameter", UnitOfMeasure.distance,
                    sphere.SphereDiameter, v => sphere.SphereDiameter = v);
                panel.CreateAndAddTextBoxRow(nf, "Fill Level (%)", sphere.FillFraction * 100.0,
                    (tb, e) => { if (UnitOpEditorRows.TryParse(tb.Text, out var v)) sphere.FillFraction = v / 100.0; });
                panel.CreateAndAddCheckBoxRow("Store at the temperature of the inlet", sphere.TemperatureFromInlet,
                    (cb, e) => sphere.TemperatureFromInlet = cb.IsChecked == true);
                panel.CreateAndAddValueUnitRow(sphere, "Storage Temperature", UnitOfMeasure.temperature,
                    sphere.StorageTemperature, v => sphere.StorageTemperature = v);
                panel.CreateAndAddValueUnitRow(sphere, "Vapor Outlet Flow", UnitOfMeasure.massflow,
                    sphere.VaporOutletFlow, v => sphere.VaporOutletFlow = v);

                panel.CreateAndAddLabelRow("Design and Relief");
                panel.CreateAndAddValueUnitRow(sphere, "Design Pressure", UnitOfMeasure.pressure,
                    sphere.DesignPressure, v => sphere.DesignPressure = v);
                panel.CreateAndAddValueUnitRow(sphere, "Design Temperature", UnitOfMeasure.temperature,
                    sphere.DesignTemperature, v => sphere.DesignTemperature = v);
                panel.CreateAndAddValueUnitRow(sphere, "Relief Set Pressure", UnitOfMeasure.pressure,
                    sphere.ReliefSetPressure, v => sphere.ReliefSetPressure = v);
                panel.CreateAndAddTextBoxRow(nf, "Maximum Fill Level (%)", sphere.MaximumFillFraction * 100.0,
                    (tb, e) => { if (UnitOpEditorRows.TryParse(tb.Text, out var v)) sphere.MaximumFillFraction = v / 100.0; });

                panel.CreateAndAddLabelRow("Fire Protection");
                panel.CreateAndAddCheckBoxRow("Fireproofing on the legs", sphere.LegFireproofing,
                    (cb, e) => sphere.LegFireproofing = cb.IsChecked == true);
                panel.CreateAndAddTextBoxRow(nf, "Fireproofing Rating (min)", sphere.FireproofingRating,
                    (tb, e) => { if (UnitOpEditorRows.TryParse(tb.Text, out var v)) sphere.FireproofingRating = v; });
                panel.CreateAndAddCheckBoxRow("Water spray", sphere.WaterSpray,
                    (cb, e) => sphere.WaterSpray = cb.IsChecked == true);
                panel.CreateAndAddCheckBoxRow("Insulated", sphere.Insulated,
                    (cb, e) => sphere.Insulated = cb.IsChecked == true);
                panel.CreateAndAddValueUnitRow(sphere, "Insulation Thickness", UnitOfMeasure.distance,
                    sphere.InsulationThickness, v => sphere.InsulationThickness = v);

                panel.CreateAndAddLabelRow("Supports and Access");
                panel.CreateAndAddTextBoxRow("0", "Number of Legs (0 = automatic)", sphere.LegCount,
                    (tb, e) => { if (UnitOpEditorRows.TryParse(tb.Text, out var v) && v >= 0) sphere.LegCount = (int)System.Math.Round(v); });
                panel.CreateAndAddValueUnitRow(sphere, "Bottom Elevation", UnitOfMeasure.distance,
                    sphere.BottomElevation, v => sphere.BottomElevation = v);
                panel.CreateAndAddCheckBoxRow("Stair to the top", sphere.HasStair,
                    (cb, e) => sphere.HasStair = cb.IsChecked == true);
                panel.CreateAndAddCheckBoxRow("Platform on the top", sphere.HasTopPlatform,
                    (cb, e) => sphere.HasTopPlatform = cb.IsChecked == true);
            },
            results: panel =>
            {
                if (!sphere.Calculated) return;
                panel.CreateAndAddResultRow(sphere, "Pressure", UnitOfMeasure.pressure, sphere.ContentPressure);
                panel.CreateAndAddResultRow(sphere, "Bottom Pressure", UnitOfMeasure.pressure, sphere.BottomPressure);
                panel.CreateAndAddResultRow(sphere, "Content Temperature", UnitOfMeasure.temperature, sphere.ContentTemperature);
                panel.CreateAndAddResultRow(sphere, "Content Vapor Fraction", sphere.ContentVaporFraction);
                panel.CreateAndAddResultRow(sphere, "Sphere Volume", UnitOfMeasure.volume, sphere.SphereVolume);
                panel.CreateAndAddResultRow(sphere, "Liquid Volume", UnitOfMeasure.volume, sphere.StoredLiquidVolume);
                panel.CreateAndAddResultRow(sphere, "Vapor Volume", UnitOfMeasure.volume, sphere.StoredVaporVolume);
                panel.CreateAndAddResultRow(sphere, "Liquid Mass", UnitOfMeasure.mass, sphere.StoredLiquidMass);
                panel.CreateAndAddResultRow(sphere, "Vapor Mass", UnitOfMeasure.mass, sphere.StoredVaporMass);
                panel.CreateAndAddResultRow(sphere, "Total Mass", UnitOfMeasure.mass, sphere.StoredMass);
                panel.CreateAndAddResultRow(sphere, "Liquid Density", UnitOfMeasure.density, sphere.StoredLiquidDensity);
                panel.CreateAndAddResultRow(sphere, "Vapor Density", UnitOfMeasure.density, sphere.StoredVaporDensity);
                panel.CreateAndAddResultRow(sphere, "Liquid Height", UnitOfMeasure.distance, sphere.LiquidHeight);
                panel.CreateAndAddResultRow(sphere, "Wetted Area", UnitOfMeasure.area, sphere.WettedArea);
                panel.CreateAndAddResultRow(sphere, "Heat Duty", UnitOfMeasure.heatflow, sphere.DeltaQ.GetValueOrDefault());
            });
        }

    }

}
