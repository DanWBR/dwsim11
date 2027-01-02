using Avalonia.Controls;
using DWSIM.UI.Shared.Avalonia;
using DWSIM.Interfaces.Enums;
using DWSIM.Localization;
using EnergyStream = DWSIM.UnitOperations.Streams.EnergyStream;

namespace DWSIM.UI.Desktop.Editors
{

    /// <summary>
    /// Energy stream editor, as the Windows EditingForm_EnergyStream lays it out: general info,
    /// connections, the energy flow, the temperature of the heat and the notes. The energy flow is read-only while something
    /// upstream is feeding the stream, which is what the Windows form does with its inlet.
    /// </summary>
    public static class EnergyStreamEditor
    {

        public static Control Build(EnergyStream stream)
        {
            return UnitOpEditor.Build(stream,
                input: panel =>
                {
                    var driven = stream.GraphicObject.InputConnectors.Count > 0 &&
                                 stream.GraphicObject.InputConnectors[0].IsAttached;

                    panel.CreateAndAddValueUnitRow(stream, "Energy Flow / Power",
                        UnitOfMeasure.heatflow,
                        stream.EnergyFlow.GetValueOrDefault(),
                        si => stream.EnergyFlow = si,
                        enabled: !driven);

                    if (driven)
                        panel.CreateAndAddDescriptionRow(
                            "The energy flow comes from the object connected upstream.");

                    // the temperature of the heat, for the exergy analysis; empty while it isn't set
                    var temperature = panel.CreateAndAddValueUnitRow(stream, "Temperature",
                        UnitOfMeasure.temperature,
                        stream.Temperature > 0 ? stream.Temperature : double.NaN,
                        si => stream.Temperature = double.IsNaN(si) ? 0 : si,
                        emptyHint: L10n.T("not set"));
                    global::Avalonia.Controls.ToolTip.SetTip(temperature.Value, L10n.T("Temperature at which this stream carries its heat, the temperature of the heating or cooling medium. The exergy analysis uses it for the exergy of the heat."));
                },
                propertyPackage: false);
        }

    }

}
