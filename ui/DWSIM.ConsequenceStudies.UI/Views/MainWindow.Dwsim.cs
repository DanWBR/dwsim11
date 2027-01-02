using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using DWSIM.ConsequenceStudies.Core;
using DWSIM.ConsequenceStudies.Link;
using DWSIM.ConsequenceStudies.Models;

namespace DWSIM.ConsequenceStudies.UI.Views
{
    /// <summary>
    /// The window started by DWSIM for a flowsheet (--dwsim-port and --dwsim-token on its command line): the study
    /// comes from the flowsheet and goes back to it. Every change reaches the flowsheet a moment later, and the study
    /// is written to the simulation file when DWSIM saves it. Save As still writes a project file of its own.
    /// </summary>
    public partial class MainWindow
    {
        DwsimLinkClient? _dwsim;
        Dwsim3DView? _view;

        /// <summary>The 3D view of the study: DWSIM 3D, through the link.</summary>
        private Dwsim3DView Viewport3D => _view ??= new Dwsim3DView(() => _dwsim);

        /// <summary>The name of the decoration that holds the plant exported by DWSIM 3D (the study's obstacles).</summary>
        const string PlantDecorationName = "DWSIM plant";
        string? _dwsimProjectPath;
        DispatcherTimer? _dwsimPush;

        /// <summary>Whether the window works for a flowsheet of DWSIM.</summary>
        public bool IsLinkedToDwsim => _dwsim != null;

        async Task ConnectToDwsimAsync()
        {
            var args = DwsimLinkClient.FromArguments(Environment.GetCommandLineArgs());
            if (args == null) return;
            var client = new DwsimLinkClient();
            try
            {
                var welcome = await client.ConnectAsync(args.Value.port, args.Value.token);
                _dwsim = client;
                _dwsimProjectPath = (string?)welcome["projectpath"]
                    ?? Path.Combine(TempManager.GetWorkDir(), "Linked", client.FlowsheetName + ".dsproj");
                client.MessageReceived += OnDwsimMessage;
                client.MessageReceived += Viewport3D.OnDwsimMessage;
                client.Closed += () => Dispatcher.UIThread.Post(() => { _dwsim = null; UpdateTitle(); });

                // the flashes of the window use the flowsheet's property package
                var package = (string?)welcome["propertypackage"];
                if (!string.IsNullOrEmpty(package))
                {
                    var error = await Task.Run(() => DwsimThermo.UsePropertyPackage(XElement.Parse(package)));
                    if (error != null) StatusText.Text = "The flowsheet's property package isn't available here: " + error;
                }
                MenuToolsStreamGas.IsVisible = true;
                BtnShow3D.IsVisible = true;

                var xml = await client.LoadProjectAsync();
                Views.DecorationBounds.Clear();
                _scene = string.IsNullOrEmpty(xml) ? new Scene3D { Name = client.FlowsheetName } : SceneFileLoader.Load(XDocument.Parse(xml));
                _projectPath = _dwsimProjectPath;
                _isDirty = false;
                RebuildTree();
                Viewport3D.PopulateScene(_scene);
                UpdateTitle();
                StatusText.Text = string.IsNullOrEmpty(xml)
                    ? "New study for " + client.FlowsheetName
                    : "Study of " + client.FlowsheetName;
                _ = LoadPlantFromDwsimAsync();
            }
            catch (Exception ex)
            {
                client.Dispose();
                _dwsim = null;
                StatusText.Text = "Could not connect to DWSIM: " + ex.Message;
            }
        }

        void OnDwsimMessage(Newtonsoft.Json.Linq.JObject msg)
        {
            switch ((string?)msg["type"])
            {
                case "bye":
                    // the flowsheet closed; the study was already sent to it
                    Dispatcher.UIThread.Post(() => { _isDirty = false; _dwsim = null; Close(); });
                    break;
                case "raise":
                    Dispatcher.UIThread.Post(() => { Activate(); });
                    break;
            }
        }

        /// <summary>A change of the study reaches the flowsheet two seconds after the last one.</summary>
        void ScheduleDwsimPush()
        {
            if (_dwsim == null || _scene == null) return;
            if (_dwsimPush == null)
            {
                _dwsimPush = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                _dwsimPush.Tick += async (_, _) => { _dwsimPush!.Stop(); await SaveToDwsimAsync(); };
            }
            _dwsimPush.Stop();
            _dwsimPush.Start();
        }

        /// <summary>Sends the study to the flowsheet. Returns false when it didn't reach it.</summary>
        async Task<bool> SaveToDwsimAsync()
        {
            if (_dwsim == null || _scene == null) return false;
            try
            {
                var scene = _scene;
                var path = _dwsimProjectPath ?? "";
                var xml = await Task.Run(() => SceneFileSaver.BuildSceneXDocument(scene, path).ToString(SaveOptions.DisableFormatting));
                await _dwsim.SaveProjectAsync(xml);
                _isDirty = false;
                UpdateTitle();
                StatusText.Text = "The study is kept in " + _dwsim.FlowsheetName;
                return true;
            }
            catch (Exception ex)
            {
                StatusText.Text = "Could not send the study to DWSIM: " + ex.Message;
                return false;
            }
        }
    
        /// <summary>
        /// The plant as the study's obstacles: DWSIM 3D exports it (an OBJ in metres, in the plant's frame) and the study
        /// keeps it as one decoration, which DWSIM 3D doesn't draw again.
        /// </summary>
        async Task LoadPlantFromDwsimAsync()
        {
            if (_dwsim == null || _scene == null) return;
            var scene = _scene;
            try
            {
                StatusText.Text = "Reading the plant from DWSIM 3D...";
                var path = await _dwsim.PlantModelAsync();
                if (string.IsNullOrEmpty(path) || !File.Exists(path) || _scene != scene) return;
                var deco = scene.Decorations.FirstOrDefault(d => d.Name == PlantDecorationName);
                if (deco == null)
                {
                    deco = new Decoration3D
                    {
                        Name = PlantDecorationName,
                        Position = new Geometry.Point3D(0, 0, 0),
                        Rotation = new Geometry.Vector3D(0, 0, 0),
                        Scale = 1.0,
                        IsObstacle = true,
                    };
                    scene.Decorations.Add(deco);
                }
                deco.FilePath = path;
                Views.DecorationBounds.UpdateBoundingBox(deco);
                Views.DecorationBounds.FitGrid(scene, deco);
                MarkDirtyAndRefresh("The plant of " + _dwsim.FlowsheetName + " is the study's geometry.");
            }
            catch (Exception ex)
            {
                StatusText.Text = "Could not read the plant from DWSIM 3D: " + ex.Message;
            }
        }

        private async void BtnShow3D_Click(object? sender, RoutedEventArgs e)
        {
            if (_dwsim == null) return;
            try
            {
                await _dwsim.Show3DAsync();
                Viewport3D.PopulateScene(_scene);
            }
            catch (Exception ex) { StatusText.Text = "Could not open DWSIM 3D: " + ex.Message; }
        }

        /// <summary>A gas detector the user dragged in DWSIM 3D takes its new place in the study.</summary>
        void OnDetectorMovedIn3D(string id, System.Numerics.Vector3 at)
        {
            var det = _scene?.GasDetectors?.FirstOrDefault(d => d.Id == id);
            if (det == null) return;
            det.Position = new Geometry.Point3D(at.X, at.Y, det.Position.Z);
            MarkDirtyAndRefresh("Moved " + det.Name + " in DWSIM 3D.");
        }

        private async void MenuToolsStreamGas_Click(object? sender, RoutedEventArgs e) => await GasFromStreamAsync();

        /// <summary>A gas of the library from the fluid of a flowsheet stream: its compounds, mole fractions and molar masses.</summary>
        async Task GasFromStreamAsync()
        {
            if (_dwsim == null || _scene == null) return;
            try
            {
                var streams = await _dwsim.StreamsAsync();
                if (streams.Count == 0) { StatusText.Text = "The flowsheet doesn't have material streams."; return; }
                var id = await PickStreamAsync(streams);
                if (id == null) return;
                var fluid = await _dwsim.FluidAsync(id);
                var mix = new GasMixture();
                foreach (var c in fluid["compounds"]!)
                {
                    string name = (string)c["name"]!;
                    var haz = HazardDatabase.Lookup(name);
                    mix.Components.Add(new GasComponent
                    {
                        Name = name,
                        MoleFraction = (double)c["molefraction"]!,
                        MolarMass = (double?)c["molarmass"] ?? 0.029,
                        LFL = haz?.LflKgM3 ?? 0,
                        UFL = haz?.UflKgM3 ?? 0,
                        IDLH = haz?.IdlhKgM3 ?? 0
                    });
                }
                if (mix.Components.Count == 0) { StatusText.Text = "The stream doesn't have any compounds."; return; }
                var item = GasLibraryItem.FromMixture((string?)fluid["tag"] ?? id, mix);
                _scene.GasLibrary.Add(item);
                var package = (string?)fluid["propertypackage"];
                if (!string.IsNullOrEmpty(package)) await Task.Run(() => DwsimThermo.UsePropertyPackage(XElement.Parse(package)));
                MarkDirtyAndRefresh("Added the gas of stream " + item.Name + " from the flowsheet.");
            }
            catch (Exception ex)
            {
                StatusText.Text = "Could not read the stream from DWSIM: " + ex.Message;
            }
        }

        /// <summary>A list of the flowsheet's streams with their state; returns the chosen stream's id, or null.</summary>
        async Task<string?> PickStreamAsync(Newtonsoft.Json.Linq.JArray streams)
        {
            var ci = CultureInfo.CurrentCulture;
            var rows = streams.Select(s => new
            {
                Id = (string)s["id"]!,
                Text = string.Format(ci, "{0}   {1:F2} K   {2:F2} bar   {3:G4} kg/s",
                    (string?)s["tag"], (double?)s["temperature"] ?? double.NaN, ((double?)s["pressure"] ?? double.NaN) / 1e5, (double?)s["massflow"] ?? double.NaN)
            }).ToList();
            var list = new ListBox { ItemsSource = rows.Select(r => r.Text).ToList(), Height = 320 };
            var ok = new Button { Content = "OK", MinWidth = 80, IsDefault = true };
            var cancel = new Button { Content = "Cancel", MinWidth = 80, IsCancel = true };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, ok } };
            var panel = new DockPanel { Margin = new Avalonia.Thickness(12) };
            DockPanel.SetDock(buttons, Dock.Bottom);
            buttons.Margin = new Avalonia.Thickness(0, 12, 0, 0);
            var prompt = new TextBlock { Text = "The fluid of the chosen stream becomes a gas of the library.", Margin = new Avalonia.Thickness(0, 0, 0, 8) };
            DockPanel.SetDock(prompt, Dock.Top);
            panel.Children.Add(buttons);
            panel.Children.Add(prompt);
            panel.Children.Add(list);
            var dlg = new Window { Title = "Gas from a Flowsheet Stream", Width = 520, SizeToContent = SizeToContent.Height, Content = panel, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            string? chosen = null;
            ok.Click += (_, _) => { if (list.SelectedIndex >= 0) { chosen = rows[list.SelectedIndex].Id; dlg.Close(); } };
            cancel.Click += (_, _) => dlg.Close();
            list.DoubleTapped += (_, _) => { if (list.SelectedIndex >= 0) { chosen = rows[list.SelectedIndex].Id; dlg.Close(); } };
            await dlg.ShowDialog(this);
            return chosen;
        }
    }
}
