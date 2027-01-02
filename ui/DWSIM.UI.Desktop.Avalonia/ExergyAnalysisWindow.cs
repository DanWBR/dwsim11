using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DWSIM.Interfaces;
using DWSIM.Interfaces.Enums.GraphicObjects;
using DWSIM.Thermodynamics.Exergy;
using DWSIM.UI.Shared.Avalonia;
using cv = DWSIM.SharedClasses.SystemsOfUnits.Converter;
using DWSIM.Localization;

namespace DWSIM.UI.Desktop.Avalonia;

/// <summary>
/// Exergy analysis of the flowsheet: exergy of the streams, exergy balance of the unit operations
/// and of a zone, internal and external losses, simple and rational efficiencies, and the usual ways
/// to reduce the losses. The settings are kept in the flowsheet (<see cref="ExergyStudy"/>), so they
/// travel with the simulation file and the report section reads them.
/// </summary>
public sealed class ExergyAnalysisWindow : Window
{
    private readonly IFlowsheet _fs;
    private readonly IUnitsOfMeasure _su;
    private readonly string _nf;
    private readonly ExergyStudy _study;
    private CancellationTokenSource? _cts;
    private ExergyBalanceResult? _result;

    private readonly List<ISimulationObject> _units;
    private readonly List<ISimulationObject> _outlets;
    private readonly List<ISimulationObject> _energy;
    private readonly List<ISimulationObject> _heatOut;
    private readonly HashSet<string> _tags;

    private readonly HashSet<string> _zone = new();
    private readonly HashSet<string> _waste = new();

    private Button _run = null!, _cancel = null!;
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly ProgressBar _progress = new() { IsIndeterminate = true, Width = 160, Height = 8, IsVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
    private readonly StackPanel _warnings = new() { Spacing = 6 };
    private readonly StackPanel _summary = new() { Spacing = 2 };
    private readonly StackPanel _hints = new() { Spacing = 2 };
    private readonly XYPlot _plot = new() { MinHeight = 260, Margin = new Thickness(4) };
    private readonly DataGrid _unitsGrid = NewGrid();
    private readonly DataGrid _materialGrid = NewGrid();
    private readonly DataGrid _energyGrid = NewGrid();

    private static readonly List<string> Tables = new() { "Rivero and Garfias (2006)", "Kotas (1995)", "Szargut (1989)" };
    private static readonly List<string> Kinds = new() { "Automatic", "Work", "Heat" };
    private static readonly List<string> Effects = new() { "Automatic", "None", "Exergy gained by the material streams", "Work delivered", "Heat delivered to other units" };

    private static DataGrid NewGrid() => new()
    {
        IsReadOnly = true, AutoGenerateColumns = false, CanUserSortColumns = true, MinHeight = 120, MaxHeight = 380,
        GridLinesVisibility = DataGridGridLinesVisibility.All
    };

    /// <summary>A row of the unit operations table, in the flowsheet units.</summary>
    public sealed class UnitRow
    {
        public string Name { get; init; } = "";
        public ObjectType Type { get; init; }
        public string Tag { get; init; } = "";
        public string Input { get; init; } = "";
        public string Useful { get; init; } = "";
        public string External { get; init; } = "";
        public string Irreversibility { get; init; } = "";
        public string Defect { get; init; } = "";
        public string Simple { get; init; } = "";
        public string Rational { get; init; } = "";
    }

    /// <summary>A row of the material streams table, in the flowsheet units.</summary>
    public sealed class MaterialRow
    {
        public string Tag { get; init; } = "";
        public string MassFlow { get; init; } = "";
        public string Thermal { get; init; } = "";
        public string Mechanical { get; init; } = "";
        public string Chemical { get; init; } = "";
        public string Total { get; init; } = "";
    }

    /// <summary>A row of the energy streams table, in the flowsheet units.</summary>
    public sealed class EnergyRow
    {
        public string Tag { get; init; } = "";
        public string Kind { get; init; } = "";
        public string Duty { get; init; } = "";
        public string Temperature { get; init; } = "";
        public string Source { get; init; } = "";
        public string Exergy { get; init; } = "";
    }

    public ExergyAnalysisWindow(IFlowsheet flowsheet)
    {
        _fs = flowsheet;
        _su = flowsheet.FlowsheetOptions.SelectedUnitSystem;
        _nf = flowsheet.FlowsheetOptions.NumberFormat;
        _study = ExergyStudy.Load(flowsheet) ?? new ExergyStudy();

        _units = flowsheet.SimulationObjects.Values.Where(ExergyBalanceCalculator.IsUnit)
            .OrderBy(o => o.GraphicObject.Tag, StringComparer.CurrentCultureIgnoreCase).ToList();
        _outlets = flowsheet.SimulationObjects.Values
            .Where(o => o.GraphicObject != null && o.GraphicObject.ObjectType == ObjectType.MaterialStream &&
                        o.GraphicObject.InputConnectors.Count > 0 && o.GraphicObject.InputConnectors[0].IsAttached)
            .OrderBy(o => o.GraphicObject.Tag, StringComparer.CurrentCultureIgnoreCase).ToList();
        _energy = flowsheet.SimulationObjects.Values
            .Where(o => o.GraphicObject != null && o.GraphicObject.ObjectType == ObjectType.EnergyStream)
            .OrderBy(o => o.GraphicObject.Tag, StringComparer.CurrentCultureIgnoreCase).ToList();

        // energy streams that leave a unit and don't go to another one: heat rejected to the environment
        _heatOut = _energy.Where(e => e.GraphicObject.InputConnectors.Count > 0 && e.GraphicObject.InputConnectors[0].IsAttached &&
                                      (e.GraphicObject.OutputConnectors.Count == 0 || !e.GraphicObject.OutputConnectors[0].IsAttached)).ToList();
        _tags = new HashSet<string>(flowsheet.SimulationObjects.Values.Where(o => o.GraphicObject != null).Select(o => o.GraphicObject.Tag));

        foreach (var z in _study.Zone) _zone.Add(z);
        foreach (var r in _study.StreamRoles.Where(p => p.Value == StreamRole.Waste)) _waste.Add(r.Key);
        foreach (var e in _heatOut.Where(e => !_study.StreamRoles.ContainsKey(e.Name))) _waste.Add(e.Name);

        Title = "Exergy Analysis";
        Width = 1280;
        Height = 860;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        IconHelper.ApplyWindowIcon(this);
        Content = BuildContent();
        Opened += async (_, _) => await RunAsync();
    }

    // ---------------------------------------------------------------- layout

    private Control BuildContent()
    {
        var left = new ScrollViewer { Content = BuildSettingsPanel(), Padding = new Thickness(10, 8, 20, 8), AllowAutoHide = false, HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };

        _run = new Button { Content = "Calculate", MinWidth = 110, IsDefault = true };
        _run.Classes.Add("dialog");
        _run.Click += async (_, _) => await RunAsync();
        _cancel = new Button { Content = "Stop", MinWidth = 90, IsEnabled = false };
        _cancel.Classes.Add("dialog");
        _cancel.Click += (_, _) => _cts?.Cancel();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(12, 6, 12, 8), HorizontalAlignment = HorizontalAlignment.Right, Children = { _run, _cancel } };

        var leftDock = new DockPanel();
        DockPanel.SetDock(buttons, global::Avalonia.Controls.Dock.Bottom);
        leftDock.Children.Add(buttons);
        leftDock.Children.Add(left);

        string hf = _su.heatflow;
        // the columns share the width of the panel, so the whole table shows without scrolling sideways
        void Col(DataGrid g, string header, string path, double share = 1.0) => g.Columns.Add(new DataGridTextColumn { Header = header, Binding = new global::Avalonia.Data.Binding(path), Width = new DataGridLength(share, DataGridLengthUnitType.Star), MinWidth = 70 * share });
        Col(_unitsGrid, L10n.T("Unit operation"), nameof(UnitRow.Tag), 1.5);
        Col(_unitsGrid, L10n.T("Input"), nameof(UnitRow.Input));
        Col(_unitsGrid, L10n.T("Useful output"), nameof(UnitRow.Useful), 1.4);
        Col(_unitsGrid, L10n.T("External loss"), nameof(UnitRow.External), 1.3);
        Col(_unitsGrid, L10n.T("Irreversibility"), nameof(UnitRow.Irreversibility), 1.3);
        Col(_unitsGrid, L10n.T("Defect"), nameof(UnitRow.Defect));
        Col(_unitsGrid, L10n.T("Simple"), nameof(UnitRow.Simple));
        Col(_unitsGrid, L10n.T("Rational"), nameof(UnitRow.Rational));
        _unitsGrid.SelectionChanged += (_, _) => ShowHints(_unitsGrid.SelectedItem as UnitRow);

        Col(_materialGrid, L10n.T("Stream"), nameof(MaterialRow.Tag));
        Col(_materialGrid, L10n.T("Mass flow ({0})", _su.massflow), nameof(MaterialRow.MassFlow));
        Col(_materialGrid, L10n.T("Thermal"), nameof(MaterialRow.Thermal));
        Col(_materialGrid, L10n.T("Mechanical"), nameof(MaterialRow.Mechanical));
        Col(_materialGrid, L10n.T("Chemical"), nameof(MaterialRow.Chemical));
        Col(_materialGrid, L10n.T("Total"), nameof(MaterialRow.Total));

        Col(_energyGrid, L10n.T("Stream"), nameof(EnergyRow.Tag));
        Col(_energyGrid, L10n.T("Carries"), nameof(EnergyRow.Kind));
        Col(_energyGrid, L10n.T("Energy"), nameof(EnergyRow.Duty));
        Col(_energyGrid, L10n.T("Temperature ({0})", _su.temperature), nameof(EnergyRow.Temperature));
        Col(_energyGrid, L10n.T("Temperature from"), nameof(EnergyRow.Source), 1.6);
        Col(_energyGrid, L10n.T("Exergy"), nameof(EnergyRow.Exergy));

        _plot.PlotTitle = L10n.T("Exergy losses by unit operation");
        _plot.XAxisTitle = hf;
        _plot.EmptyText = L10n.T("Press Calculate to see the losses.");

        // the results in tabs: each part in a titled box, the explanations with the info mark
        var unitsBox = new StackPanel { Spacing = 6 };
        unitsBox.Children.Add(Note("i", "#2563EB", L10n.T("Defect: the share of the zone's exergy input that the unit destroys. Simple: exergy out over exergy in. Rational: desired effect over the exergy used, blank for units without a desired effect.")));
        unitsBox.Children.Add(_unitsGrid);
        var unitsPage = new StackPanel { Margin = new Thickness(4) };
        unitsPage.Children.Add(Box(L10n.T("Zone"), _summary));
        unitsPage.Children.Add(Box(L10n.T("Unit operations ({0})", hf), unitsBox));
        unitsPage.Children.Add(Box(L10n.T("Ways to reduce the losses"), _hints));
        foreach (var g in new[] { _materialGrid, _energyGrid }) { g.MaxHeight = double.PositiveInfinity; g.MinHeight = 0; }
        var tabs = new TabControl { Margin = new Thickness(4, 4, 8, 0) };
        tabs.Items.Add(new TabItem { Header = L10n.T("Unit operations"), Content = new ScrollViewer { Content = unitsPage, AllowAutoHide = false } });
        tabs.Items.Add(new TabItem { Header = L10n.T("Losses chart"), Content = Box(L10n.T("Exergy losses by unit operation"), _plot) });
        tabs.Items.Add(new TabItem { Header = L10n.T("Material streams"), Content = Box(L10n.T("Material streams (exergy in {0})", hf), _materialGrid) });
        tabs.Items.Add(new TabItem { Header = L10n.T("Energy streams"), Content = Box(L10n.T("Energy streams ({0})", hf), _energyGrid) });
        tabs.Items.Add(new TabItem { Header = L10n.T("Warnings"), Content = Box(L10n.T("Warnings"), new ScrollViewer { Content = _warnings, AllowAutoHide = false }) });
        var rightScroll = tabs;

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("440,6,*") };
        grid.ColumnDefinitions[0].MinWidth = 320;
        grid.ColumnDefinitions[2].MinWidth = 320;
        Grid.SetColumn(leftDock, 0);
        var splitter = new GridSplitter { ResizeDirection = GridResizeDirection.Columns, Background = new SolidColorBrush(Color.FromArgb(70, 128, 128, 128)), Margin = new Thickness(0, 8, 0, 8) };
        Grid.SetColumn(splitter, 1);
        Grid.SetColumn(rightScroll, 2);
        grid.Children.Add(leftDock);
        grid.Children.Add(splitter);
        grid.Children.Add(rightScroll);

        // the status line, at least 24 px tall, with the info mark and the bar of a running calculation on the right
        var bottom = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), MinHeight = 24, Margin = new Thickness(12, 4, 12, 6) };
        var mark = Mark("i", "#2563EB");
        mark.Margin = new Thickness(0, 0, 8, 0);
        bottom.Children.Add(mark);
        Grid.SetColumn(_status, 1);
        bottom.Children.Add(_status);
        Grid.SetColumn(_progress, 2);
        bottom.Children.Add(_progress);
        var line = new Border { Height = 1, Background = new SolidColorBrush(Color.FromArgb(70, 128, 128, 128)) };
        DockPanel.SetDock(line, global::Avalonia.Controls.Dock.Bottom);

        var root = new DockPanel();
        DockPanel.SetDock(bottom, global::Avalonia.Controls.Dock.Bottom);
        root.Children.Add(bottom);
        root.Children.Add(line);
        root.Children.Add(grid);
        // the tags of the flowsheet's objects are the user's names, which the translator leaves alone
        UiTranslator.SetUserNames(root, t => _tags.Contains(t));
        return root;
    }

    /// <summary>A titled box, in the style of the group boxes of the other DWSIM windows.</summary>
    private static Border Box(string title, Control content)
    {
        var dock = new DockPanel();
        var header = new TextBlock { Text = title, FontWeight = FontWeight.SemiBold, Margin = new Thickness(2, 0, 0, 6) };
        DockPanel.SetDock(header, global::Avalonia.Controls.Dock.Top);
        dock.Children.Add(header);
        dock.Children.Add(content);
        return new Border
        {
            Child = dock, Padding = new Thickness(8), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(110, 128, 128, 128)),
            CornerRadius = new CornerRadius(3), Margin = new Thickness(4, 4, 4, 6)
        };
    }

    /// <summary>A small circle with a mark: blue "i" for a note, amber "!" for a warning.</summary>
    private static Border Mark(string mark, string color) => new()
    {
        Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(Color.Parse(color)),
        VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 8, 0),
        Child = new TextBlock { Text = mark, FontSize = 10, FontWeight = FontWeight.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
    };

    /// <summary>A text with its mark on the left.</summary>
    private static Control Note(string mark, string color, string text)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        g.Children.Add(Mark(mark, color));
        var tb = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Opacity = 0.85 };
        Grid.SetColumn(tb, 1);
        g.Children.Add(tb);
        return g;
    }

    private double Show(string units, double si) => cv.ConvertFromSI(units, si);

    private string F(string units, double si) =>
        double.IsNaN(si) || double.IsInfinity(si) ? "" : Show(units, si).ToString(_nf, CultureInfo.CurrentCulture);

    /// <summary>A value that is only the rounding of the stream exergies around a unit shows as zero.</summary>
    private static double Clean(double v, double scale) => Math.Abs(v) < 1e-6 * Math.Max(1.0, Math.Abs(scale)) ? 0.0 : v;

    private static string Fraction(double v) =>
        double.IsNaN(v) || double.IsInfinity(v) ? "" : v.ToString("N3", CultureInfo.CurrentCulture);

    private AvaloniaEditorPanel BuildSettingsPanel()
    {
        var env = _study.Environment;
        var p = new AvaloniaEditorPanel();

        p.CreateAndAddLabelRow("Reference environment");
        p.CreateAndAddDescriptionRow("Exergy is the work a stream could deliver on reaching equilibrium with this environment. The standard chemical exergies of the elements refer to 25 C and 101.325 kPa; a different T0 corrects them with eq. A.14 of Kotas, which is exact only for an ideal gas.");
        p.CreateAndAddTextBoxRow(_nf, L10n.T("Temperature, T0 ({0})", _su.temperature), Show(_su.temperature, env.Temperature),
            (tb, _) => { if (UtilityHelpers.TryVal(tb.Text, out var v)) env.Temperature = cv.ConvertToSI(_su.temperature, v); });
        p.CreateAndAddTextBoxRow(_nf, L10n.T("Pressure, P0 ({0})", _su.pressure), Show(_su.pressure, env.Pressure),
            (tb, _) => { if (UtilityHelpers.TryVal(tb.Text, out var v) && v > 0) env.Pressure = cv.ConvertToSI(_su.pressure, v); });
        p.CreateAndAddDropDownRow("Element table", Tables, TableIndex(env.ElementTable),
            (dd, _) => env.ElementTable = dd.SelectedIndex switch { 1 => ElementExergyTableSource.Kotas1995, 2 => ElementExergyTableSource.Szargut1989, _ => ElementExergyTableSource.RiveroGarfias2006 });
        p.CreateAndAddCheckBoxRow("Include the chemical exergy", env.IncludeChemicalExergy,
            (cb, _) => env.IncludeChemicalExergy = cb.IsChecked == true);

        p.CreateAndAddLabelRow("Zone");
        p.CreateAndAddDescriptionRow("Tick the unit operations to analyze together. When none is ticked, the analysis covers the whole flowsheet.");
        foreach (var u in _units)
        {
            var name = u.Name;
            p.CreateAndAddCheckBoxRow(u.GraphicObject.Tag, _zone.Contains(name), (cb, _) => { if (cb.IsChecked == true) _zone.Add(name); else _zone.Remove(name); });
        }

        p.CreateAndAddLabelRow("Waste streams");
        p.CreateAndAddDescriptionRow("Tick the streams that are rejected to the environment, such as flue gas, purges and vents. Their exergy counts as an external loss; every other outlet is useful. Heat that a unit rejects without sending it to another unit starts as waste.");
        foreach (var s in _outlets.Concat(_heatOut))
        {
            var name = s.Name;
            p.CreateAndAddCheckBoxRow(s.GraphicObject.Tag, _waste.Contains(name), (cb, _) => { if (cb.IsChecked == true) _waste.Add(name); else _waste.Remove(name); });
        }

        if (_energy.Count > 0)
        {
            p.CreateAndAddLabelRow("Energy streams");
            p.CreateAndAddDescriptionRow("Energy streams of pumps, compressors and turbines carry work; the others carry heat. Enter the temperature of the heating or cooling medium of each heat flow (0 = automatic). Without it, a heat flow between two units takes the mean temperature of the unit that gives the heat, and a heat flow from outside takes the mean temperature of the process stream it heats, which leaves out the heat transfer loss.");
            foreach (var e in _energy)
            {
                var name = e.Name;
                var kind = _study.EnergyStreamKinds.TryGetValue(name, out var k) ? (k == EnergyStreamKind.Work ? 1 : 2) : 0;
                p.CreateAndAddDropDownRow(L10n.T("{0}: carries", e.GraphicObject.Tag), Kinds, kind, (dd, _) =>
                {
                    if (dd.SelectedIndex <= 0) _study.EnergyStreamKinds.Remove(name);
                    else _study.EnergyStreamKinds[name] = dd.SelectedIndex == 1 ? EnergyStreamKind.Work : EnergyStreamKind.Heat;
                });
                // the temperature is kept in the energy stream, which its editor also shows
                var es = (IEnergyStream)e;
                var t = es.Temperature > 0 ? Show(_su.temperature, es.Temperature) : 0.0;
                p.CreateAndAddTextBoxRow(_nf, L10n.T("{0}: temperature ({1})", e.GraphicObject.Tag, _su.temperature), t, (tb, _) =>
                {
                    if (!UtilityHelpers.TryVal(tb.Text, out var v) || v == 0) es.Temperature = 0;
                    else es.Temperature = cv.ConvertToSI(_su.temperature, v);
                });
            }
        }

        p.CreateAndAddLabelRow("Desired effect");
        p.CreateAndAddDescriptionRow("The rational efficiency compares what a unit is meant to produce with the exergy it uses. Automatic follows Kotas: the work of a turbine, the exergy gained by the fluid in a compressor, pump or heater, the gain of the heated stream in a heat exchanger and the gain of the products in a separation. Mixers and reactors don't have one.");
        foreach (var u in _units)
        {
            var name = u.Name;
            var idx = _study.DesiredEffects.TryGetValue(name, out var r) ? (int)r : 0;
            p.CreateAndAddDropDownRow(u.GraphicObject.Tag, Effects, idx, (dd, _) =>
            {
                if (dd.SelectedIndex <= 0) _study.DesiredEffects.Remove(name);
                else _study.DesiredEffects[name] = (DesiredEffectRule)dd.SelectedIndex;
            });
        }

        return p;
    }

    private static int TableIndex(ElementExergyTableSource s) => s switch
    {
        ElementExergyTableSource.Kotas1995 => 1,
        ElementExergyTableSource.Szargut1989 => 2,
        _ => 0
    };

    // ---------------------------------------------------------------- run

    private async Task RunAsync()
    {
        _study.Zone = _zone.Where(z => _units.Any(u => u.Name == z)).ToList();
        _study.StreamRoles = _waste.ToDictionary(w => w, _ => StreamRole.Waste);
        foreach (var e in _heatOut.Where(e => !_waste.Contains(e.Name))) _study.StreamRoles[e.Name] = StreamRole.Useful;
        _study.Save(_fs);

        _cts = new CancellationTokenSource();
        _run.IsEnabled = false; _cancel.IsEnabled = true;
        _progress.IsVisible = true;
        _status.Text = L10n.T("Calculating the exergy of the streams...");
        var token = _cts.Token;
        try
        {
            var study = _study;
            _result = await Task.Run(() => ExergyBalanceCalculator.Calculate(_fs, study, token), token);
            ShowResult(_result);
            _status.Text = _result.Warnings.Count == 0
                ? L10n.T("Done. The settings are kept in the flowsheet; save the simulation file to keep them.")
                : L10n.N("Done, with one warning (see the results). The settings are kept in the flowsheet; save the simulation file to keep them.",
                         "Done, with {0} warnings (see the results). The settings are kept in the flowsheet; save the simulation file to keep them.",
                         _result.Warnings.Distinct().Count(), _result.Warnings.Distinct().Count());
        }
        catch (OperationCanceledException)
        {
            _status.Text = L10n.T("Stopped.");
        }
        catch (Exception ex)
        {
            _status.Text = L10n.T("The exergy analysis failed: {0}", ex.Message);
        }
        finally
        {
            _run.IsEnabled = true; _cancel.IsEnabled = false;
            _progress.IsVisible = false;
            _cts.Dispose(); _cts = null;
        }
    }

    private void ShowResult(ExergyBalanceResult r)
    {
        string hf = _su.heatflow;
        var z = r.Zone;

        _summary.Children.Clear();
        var p = new AvaloniaEditorPanel();
        p.CreateAndAddTwoLabelsRow(L10n.T("Exergy input ({0})", hf), F(hf, z.InputRate));
        p.CreateAndAddTwoLabelsRow(L10n.T("Useful exergy output ({0})", hf), F(hf, z.UsefulOutputRate));
        p.CreateAndAddTwoLabelsRow(L10n.T("External loss, waste streams ({0})", hf), F(hf, z.ExternalLoss));
        p.CreateAndAddTwoLabelsRow(L10n.T("Internal loss, irreversibility ({0})", hf), F(hf, z.Irreversibility));
        p.CreateAndAddTwoLabelsRow(L10n.T("Simple efficiency"), Fraction(z.SimpleEfficiency));
        p.CreateAndAddTwoLabelsRow(L10n.T("Efficiency with the external losses"), Fraction(z.EfficiencyWithExternalLosses));
        _summary.Children.Add(p);

        _warnings.Children.Clear();
        foreach (var w in r.Warnings.Distinct()) _warnings.Children.Add(Note("!", "#D97706", w));
        if (_warnings.Children.Count == 0) _warnings.Children.Add(Note("i", "#2563EB", L10n.T("The calculation didn't give any warning.")));

        var units = r.Units.OrderByDescending(u => u.Irreversibility).ToList();
        _unitsGrid.ItemsSource = units.Select(b => new UnitRow
        {
            Name = b.Name, Type = b.ObjectType, Tag = b.Tag,
            Input = F(hf, b.InputRate), Useful = F(hf, b.UsefulOutputRate), External = F(hf, b.ExternalLoss),
            Irreversibility = F(hf, Clean(b.Irreversibility, b.InputRate)), Defect = Fraction(Clean(b.EfficiencyDefect, 1.0)),
            Simple = Fraction(b.SimpleEfficiency), Rational = Fraction(b.RationalEfficiency)
        }).ToList();

        var top = r.Units.OrderByDescending(u => u.Irreversibility + u.ExternalLoss).Take(15).Reverse().ToList();
        _plot.Clear();
        _plot.PlotTitle = L10n.T("Exergy losses by unit operation");
        _plot.XAxisTitle = hf;
        _plot.CategoryLabels = top.Select(u => u.Tag).ToList();
        var internalEnd = top.Select(u => Show(hf, Math.Max(0.0, u.Irreversibility))).ToList();
        var totalEnd = top.Select((u, i) => internalEnd[i] + Show(hf, Math.Max(0.0, u.ExternalLoss))).ToList();
        _plot.AddHorizontalBars(L10n.T("Internal (irreversibility)"), top.Select(_ => 0.0).ToList(), internalEnd);
        if (top.Any(u => u.ExternalLoss > 0.0)) _plot.AddHorizontalBars(L10n.T("External (waste streams)"), internalEnd, totalEnd);
        _plot.InvalidateVisual();

        _materialGrid.ItemsSource = r.MaterialStreams.Values.Where(v => v != null)
            .OrderBy(v => v.StreamTag, StringComparer.CurrentCultureIgnoreCase)
            .Select(v => new MaterialRow
            {
                Tag = v.StreamTag, MassFlow = F(_su.massflow, v.MassFlow), Thermal = F(hf, v.ThermalRate),
                Mechanical = F(hf, v.MechanicalRate), Chemical = v.ChemicalIncluded ? F(hf, v.ChemicalRate) : "",
                Total = F(hf, v.TotalRate)
            }).ToList();

        _energyGrid.ItemsSource = r.EnergyStreams.Values
            .OrderBy(v => v.StreamTag, StringComparer.CurrentCultureIgnoreCase)
            .Select(v => new EnergyRow
            {
                Tag = v.StreamTag,
                Kind = v.Kind == EnergyStreamKind.Work ? L10n.T("Work") : L10n.T("Heat"),
                Duty = F(hf, v.Duty),
                Temperature = F(_su.temperature, v.Temperature),
                Source = v.TemperatureSource switch
                {
                    HeatTemperatureSource.UserEntered => L10n.T("Entered"),
                    HeatTemperatureSource.SourceUnit => L10n.T("Unit that gives the heat"),
                    HeatTemperatureSource.ReceivingUnit => L10n.T("Process stream it heats"),
                    _ => ""
                },
                Exergy = F(hf, v.Rate)
            }).ToList();

        ShowHints(_unitsGrid.ItemsSource is List<UnitRow> rows && rows.Count > 0 ? rows[0] : null);
    }

    private void ShowHints(UnitRow? row)
    {
        _hints.Children.Clear();
        if (row == null)
        {
            _hints.Children.Add(new TextBlock { Text = L10n.T("Select a unit operation in the table to see the usual sources of its losses."), Opacity = 0.7, TextWrapping = TextWrapping.Wrap });
            return;
        }
        var list = ExergyImprovementHints.For(row.Type);
        var p = new AvaloniaEditorPanel();
        if (list.Count == 0)
        {
            p.CreateAndAddDescriptionRow(L10n.T("{0}: Table 3 of Ghannadzadeh et al. (2012) doesn't cover this kind of unit operation.", row.Tag));
        }
        else
        {
            p.CreateAndAddDescriptionRow(L10n.T("{0}: usual sources of irreversibility and ways to reduce them, from Table 3 of Ghannadzadeh et al. (2012).", row.Tag));
            foreach (var h in list)
            {
                var g = new Grid { ColumnDefinitions = new ColumnDefinitions("2*,3*"), Margin = new Thickness(0, 2, 0, 2) };
                var src = new TextBlock { Text = h.Item1, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 12, 0) };
                var way = new TextBlock { Text = h.Item2, TextWrapping = TextWrapping.Wrap };
                Grid.SetColumn(way, 1);
                g.Children.Add(src);
                g.Children.Add(way);
                p.CreateAndAddControlRow(g);
            }
        }
        _hints.Children.Add(p);
    }
}
