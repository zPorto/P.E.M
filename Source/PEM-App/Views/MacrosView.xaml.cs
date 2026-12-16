using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using CodKbmBridge.Models;
using CodKbmBridge.Services;
using CodKbmBridge.ViewModels;
using Microsoft.Win32;

namespace CodKbmBridge.Views;

// Macros page: the macro folder on the left, the selected macro's editor on the right.
// Every change is saved to the macro's file shortly after it is made.
public partial class MacrosView : UserControl
{
    public static readonly DependencyProperty ControlOptionsProperty =
        DependencyProperty.Register(nameof(ControlOptions), typeof(IReadOnlyList<ControlOption>), typeof(MacrosView));
    public static readonly DependencyProperty ConditionOptionsProperty =
        DependencyProperty.Register(nameof(ConditionOptions), typeof(IReadOnlyList<ChoiceOption<MacroCondition>>), typeof(MacrosView));

    public IReadOnlyList<ControlOption> ControlOptions
    {
        get => (IReadOnlyList<ControlOption>)GetValue(ControlOptionsProperty);
        set => SetValue(ControlOptionsProperty, value);
    }
    public IReadOnlyList<ChoiceOption<MacroCondition>> ConditionOptions
    {
        get => (IReadOnlyList<ChoiceOption<MacroCondition>>)GetValue(ConditionOptionsProperty);
        set => SetValue(ConditionOptionsProperty, value);
    }

    private readonly List<MacroViewModel> _items = new();
    private readonly DispatcherTimer _saveTimer;
    private MacroViewModel? _current;
    private MacroViewModel? _dirty;
    private bool _reloading;

    public MacrosView()
    {
        InitializeComponent();
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _saveTimer.Tick += (_, _) => FlushSave();

        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is MainViewModel o) { o.PropertyChanged -= OnMainVm; o.ConfigReloaded -= OnConfigReloaded; }
            if (e.NewValue is MainViewModel n) { n.PropertyChanged += OnMainVm; n.ConfigReloaded += OnConfigReloaded; }
            BuildOptions();
            Reload(keepName: null);
        };
        LocalizationService.LanguageChanged += () =>
        {
            BuildOptions();
            foreach (var m in _items) m.RefreshTexts();
            ShowFolder();
            UpdateConflict();
        };
        IsVisibleChanged += (_, _) => { if (!IsVisible) FlushSave(); };
    }

    private MainViewModel? Vm => DataContext as MainViewModel;
    private MacroLibrary? Lib => Vm?.MacroLibrary;
    private PadBrand Brand => Vm?.ActiveProfile?.Brand ?? PadBrand.Xbox;

    // The config editor reloaded the macro folder: the old objects are gone.
    private void OnConfigReloaded()
    {
        _saveTimer.Stop();
        _dirty = null;
        Reload(_current?.Name);
    }

    private void OnMainVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.ActiveProfile) or nameof(MainViewModel.PaletteBrand))
        {
            BuildOptions();
            foreach (var m in _items) m.RefreshTexts();
            Timeline.Redraw();
            UpdateConflict();
        }
    }

    private void BuildOptions()
    {
        // Built once, then only renamed, so the drop-downs keep each macro's inputs and condition.
        if (ControlOptions is null)
            ControlOptions = MacroViewModel.ControlOptions(Brand);
        else
            foreach (var o in ControlOptions) o.Name = ControlText.Name(o.Control, Brand);

        ConditionOptions ??= new[]
        {
            new ChoiceOption<MacroCondition>(MacroCondition.Always,      ""),
            new ChoiceOption<MacroCondition>(MacroCondition.AdsOnly,     ""),
            new ChoiceOption<MacroCondition>(MacroCondition.WhileFiring, ""),
            new ChoiceOption<MacroCondition>(MacroCondition.NotFiring,   ""),
        };
        foreach (var o in ConditionOptions)
            o.Name = Loc.T(o.Value switch
            {
                MacroCondition.AdsOnly     => "S.Macros.Cond.Ads",
                MacroCondition.WhileFiring => "S.Macros.Cond.Firing",
                MacroCondition.NotFiring   => "S.Macros.Cond.NotFiring",
                _                          => "S.Macros.Cond.Always",
            });
    }

    // ---- list -----------------------------------------------------------------------

    private void Reload(string? keepName)
    {
        var lib = Lib;
        if (lib is null) return;
        FlushSave();
        _reloading = true;
        foreach (var m in _items) m.Changed -= OnMacroChanged;
        _items.Clear();
        foreach (var m in lib.Items.OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var vm = new MacroViewModel(m, () => Brand);
            vm.Changed += OnMacroChanged;
            _items.Add(vm);
        }
        MacroList.ItemsSource = null;
        MacroList.ItemsSource = _items;
        _reloading = false;
        MacroList.SelectedItem = _items.FirstOrDefault(i => i.Name == keepName) ?? _items.FirstOrDefault();
        if (MacroList.SelectedItem is null) Select(null);
        ShowFolder();
    }

    private void ShowFolder()
    {
        var lib = Lib;
        if (lib is null) return;
        FolderText.Text = lib.Folder;
        if (lib.LoadErrors.Count > 0)
        {
            LoadErrorsText.Text = Loc.T("S.MacroFolder.Skipped") + "\n" + string.Join("\n", lib.LoadErrors.Take(6)) +
                                  (lib.LoadErrors.Count > 6 ? "\n…" : "");
            LoadErrorsText.Visibility = Visibility.Visible;
        }
        else LoadErrorsText.Visibility = Visibility.Collapsed;
    }

    private void MacroList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_reloading) return;
        FlushSave();
        Select(MacroList.SelectedItem as MacroViewModel);
    }

    private void Select(MacroViewModel? vm)
    {
        _current = vm;
        Editor.DataContext = vm;
        Timeline.DataContext = vm;
        Editor.Visibility = vm is null ? Visibility.Collapsed : Visibility.Visible;
        EmptyHint.Visibility = vm is null ? Visibility.Visible : Visibility.Collapsed;
        NameBox.Text = vm?.Name ?? "";
        CopiedNotice.Visibility = Visibility.Collapsed;
        UpdateConflict();
    }

    // ---- saving -----------------------------------------------------------------------

    private void OnMacroChanged()
    {
        if (_reloading) return;
        // Changed fires for the macro being edited; the list item may be a different instance after a reload.
        _dirty = _current;
        _saveTimer.Stop();
        _saveTimer.Start();
        Timeline.Redraw();
        UpdateConflict();
    }

    private void FlushSave()
    {
        _saveTimer.Stop();
        var vm = _dirty;
        _dirty = null;
        if (vm is null || Lib is not { } lib) return;
        try { lib.Save(vm.Model); }
        catch (Exception ex)
        {
            PemMessage.Show(Loc.T("S.Msg.MacroSaveFailed") + "\n\n" + ex.Message, Loc.T("S.Nav.Macros"), PemMessageKind.Error);
        }
    }

    // ---- name ---------------------------------------------------------------------------

    private void CommitName()
    {
        var vm = _current;
        if (vm is null || Lib is not { } lib) return;
        var wanted = MacroRules.CleanName(NameBox.Text);
        if (wanted == vm.Name) { NameBox.Text = vm.Name; return; }
        var unique = lib.UniqueName(wanted, vm.Model);
        vm.Name = unique;
        NameBox.Text = unique;
        FlushSave();
    }

    private void NameBox_LostFocus(object sender, RoutedEventArgs e) => CommitName();

    private void NameBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { CommitName(); e.Handled = true; }
        else if (e.Key == Key.Escape) { NameBox.Text = _current?.Name ?? ""; e.Handled = true; }
    }

    // ---- trigger ---------------------------------------------------------------------------

    private void CaptureKey_Click(object sender, RoutedEventArgs e)
    {
        if (_current is null) return;
        var dlg = new CaptureDialog(Loc.T("S.MacroEd.CaptureTitle")) { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() != true || dlg.Captured is null) return;
        var t = dlg.Captured;
        if (t.Kind == InputKind.Key && Vm is { } vm &&
            (t.Code & 0xFF) == vm.ToggleScanCodeRaw && ((t.Code & KeyNames.Extended) != 0) == vm.ToggleExtendedRaw)
        {
            PemMessage.Show(Loc.T("S.MacroEd.KeyIsToggle"), Loc.T("S.Nav.Macros"), PemMessageKind.Warning);
            return;
        }
        _current.SetKey(t);
    }

    private void ClearKey_Click(object sender, RoutedEventArgs e) => _current?.SetKey(new InputTrigger());

    // A key that also drives a bind in the active profile does both at once.
    private void UpdateConflict()
    {
        var vm = _current;
        var profile = Vm?.ActiveProfile?.Model;
        string? text = null;
        if (vm is not null && profile is not null && vm.Model.Source == MacroSource.Key && !vm.Model.Key.IsEmpty)
        {
            var clash = profile.Binds.FirstOrDefault(b => b.Enabled && !b.Trigger.IsEmpty && b.Trigger.SameAs(vm.Model.Key));
            if (clash is not null)
                text = Loc.F("S.MacroEd.KeyClash", ControlText.Name(clash.Control, Brand), profile.Name);
        }
        var others = vm is null ? null : _items.Where(o => o != vm && o.Enabled && o.Model.Source == vm.Model.Source &&
                                                         (vm.Model.Source == MacroSource.Key
                                                             ? !vm.Model.Key.IsEmpty && o.Model.Key.SameAs(vm.Model.Key)
                                                             : vm.Model.Control != PadControl.None && o.Model.Control == vm.Model.Control))
                                               .Select(o => o.Name).ToList();
        if (others is { Count: > 0 })
            text = (text is null ? "" : text + "\n") + Loc.F("S.MacroEd.SharedTrigger", string.Join(", ", others));
        ConflictText.Text = text ?? "";
        ConflictText.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
    }

    // ---- steps -------------------------------------------------------------------------------

    private static MacroStepViewModel? StepOf(object sender) => (sender as FrameworkElement)?.DataContext as MacroStepViewModel;

    private void AddStep_Click(object sender, RoutedEventArgs e)
    {
        if (_current is null) return;
        if (_current.Steps.Count >= MacroRules.MaxSteps)
        {
            PemMessage.Show(Loc.F("S.Msg.MacroTooManySteps", MacroRules.MaxSteps), Loc.T("S.Nav.Macros"), PemMessageKind.Warning);
            return;
        }
        _current.AddStep();
    }

    private void StepUp_Click(object sender, RoutedEventArgs e)     { if (StepOf(sender) is { } s) _current?.MoveStep(s, -1); }
    private void StepDown_Click(object sender, RoutedEventArgs e)   { if (StepOf(sender) is { } s) _current?.MoveStep(s, +1); }
    private void StepRemove_Click(object sender, RoutedEventArgs e) { if (StepOf(sender) is { } s) _current?.RemoveStep(s); }

    // ---- list buttons ------------------------------------------------------------------------

    private void AddAndSelect(Macro m)
    {
        if (Lib is not { } lib) return;
        m.Name = lib.UniqueName(m.Name, null);
        m.FileName = null;
        try { lib.Save(m); }
        catch (Exception ex)
        {
            PemMessage.Show(Loc.T("S.Msg.MacroSaveFailed") + "\n\n" + ex.Message, Loc.T("S.Nav.Macros"), PemMessageKind.Error);
            return;
        }
        Reload(m.Name);
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        FlushSave();
        AddAndSelect(new Macro
        {
            Name = Loc.T("S.Macros.NewName"),
            Source = MacroSource.Key,
            Activation = MacroActivation.OncePerPress,
            Condition = MacroCondition.Always,
            LoopCount = 1,
            Steps = { new MacroStep { Control = PadControl.A, Percent = 100, HoldMs = 50 } },
        });
    }

    private void Duplicate_Click(object sender, RoutedEventArgs e)
    {
        if (_current is null) return;
        FlushSave();
        var copy = _current.Model.Clone();
        copy.Key = new InputTrigger();            // a copy on the same key would start together with the original
        copy.Source = _current.Model.Source;
        AddAndSelect(copy);
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_current is null || Lib is not { } lib) return;
        if (!PemMessage.Confirm(Loc.F("S.Msg.DeleteMacro", _current.Name), Loc.T("S.Nav.Macros"), Loc.T("S.Macros.Delete"))) return;
        _saveTimer.Stop();
        _dirty = null;
        try { lib.Delete(_current.Model); }
        catch (Exception ex)
        {
            PemMessage.Show(ex.Message, Loc.T("S.Nav.Macros"), PemMessageKind.Error);
        }
        Reload(null);
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = Loc.T("S.File.MacroFilter") + "|*.json", Multiselect = true };
        if (dlg.ShowDialog() != true) return;
        FlushSave();
        string? last = null;
        var errors = new List<string>();
        foreach (var file in dlg.FileNames)
        {
            try
            {
                if (new FileInfo(file).Length > MacroLibrary.MaxFileBytes) throw new InvalidDataException(Loc.T("S.Msg.FileTooLarge"));
                var m = MacroLibrary.Parse(File.ReadAllText(file));
                if (m.Name == "Macro") m.Name = MacroRules.CleanName(Path.GetFileNameWithoutExtension(file));
                m.Name = Lib!.UniqueName(m.Name, null);
                m.FileName = null;
                Lib.Save(m);
                last = m.Name;
            }
            catch (Exception ex) { errors.Add($"{Path.GetFileName(file)}: {ex.Message}"); }
        }
        Reload(last);
        if (errors.Count > 0)
            PemMessage.Show(Loc.T("S.Msg.ImportFailed") + "\n\n" + string.Join("\n", errors), Loc.T("S.Msg.ImportFailedTitle"), PemMessageKind.Error);
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_current is null) return;
        FlushSave();
        var dlg = new SaveFileDialog
        {
            Filter = Loc.T("S.File.MacroFilter") + "|*.json",
            FileName = MacroLibrary.SafeFileName(_current.Name) + ".json",
        };
        if (dlg.ShowDialog() != true) return;
        try { File.WriteAllText(dlg.FileName, MacroLibrary.ToJson(_current.Model)); }
        catch (Exception ex)
        {
            PemMessage.Show(Loc.T("S.Msg.ExportFailed") + "\n\n" + ex.Message, Loc.T("S.Nav.Macros"), PemMessageKind.Error);
        }
    }

    // ---- folder -------------------------------------------------------------------------------

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        if (Lib is not { } lib) return;
        try
        {
            Directory.CreateDirectory(lib.Folder);
            System.Diagnostics.Process.Start("explorer.exe", lib.Folder);
        }
        catch (Exception ex) { PemMessage.Show(ex.Message, Loc.T("S.Nav.Macros"), PemMessageKind.Error); }
    }

    private void ChangeFolder_Click(object sender, RoutedEventArgs e)
    {
        if (Lib is not { } lib) return;
        var dlg = new OpenFolderDialog { Title = Loc.T("S.MacroFolder.Pick"), InitialDirectory = lib.Folder };
        if (dlg.ShowDialog() != true) return;
        SwitchFolder(dlg.FolderName);
    }

    private void DefaultFolder_Click(object sender, RoutedEventArgs e) => SwitchFolder(null);

    private void SwitchFolder(string? folder)
    {
        if (Lib is not { } lib) return;
        FlushSave();
        string target = folder ?? MacroLibrary.DefaultFolder;
        if (string.Equals(Path.GetFullPath(target).TrimEnd('\\'), Path.GetFullPath(lib.Folder).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            return;
        bool copy = lib.Items.Count > 0 &&
                    PemMessage.Confirm(Loc.F("S.MacroFolder.CopyAsk", lib.Items.Count, target), Loc.T("S.MacroFolder.Title"),
                                       Loc.T("S.MacroFolder.CopyYes"), PemMessageKind.Info);
        try { lib.SetFolder(folder, copy); }
        catch (Exception ex) { PemMessage.Show(ex.Message, Loc.T("S.MacroFolder.Title"), PemMessageKind.Error); }
        Reload(_current?.Name);
    }

    private void Reload_Click(object sender, RoutedEventArgs e)
    {
        FlushSave();
        Lib?.Load();
        Reload(_current?.Name);
    }

    // ---- JSON and AI prompt ----------------------------------------------------------------------

    private void EditJson_Click(object sender, RoutedEventArgs e)
    {
        if (_current is null || Lib is not { } lib) return;
        FlushSave();
        var vm = _current;
        var dlg = new JsonEditorWindow(Loc.F("S.Json.MacroTitle", vm.Name), Loc.T("S.Json.MacroHint"),
                                       MacroLibrary.ToJson(vm.Model), text => MacroLibrary.Parse(text))
        {
            Owner = Window.GetWindow(this),
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var fresh = MacroLibrary.Parse(dlg.Text);
            lib.Replace(vm.Model, fresh);
            Reload(fresh.Name);
        }
        catch (Exception ex)
        {
            PemMessage.Show(Loc.T("S.Json.ApplyFailed") + "\n\n" + ex.Message, Loc.T("S.Nav.Macros"), PemMessageKind.Error);
        }
    }

    private void CopyPrompt_Click(object sender, RoutedEventArgs e)
    {
        if (_current is null) return;
        FlushSave();
        var m = _current.Model;
        var controls = string.Join(", ", ControlOptions.Select(o => $"\"{o.Control}\" ({o.Name})"));
        string prompt =
$@"You are writing one macro for P.E.M, a program that turns keyboard and mouse into a virtual Xbox controller.
Return ONLY a JSON object (no prose, no code fences) with exactly these fields:

{{
  ""Name"": string,
  ""Enabled"": true,
  ""Description"": string,
  ""Source"": ""{m.Source}"",
  ""Key"": {System.Text.Json.JsonSerializer.Serialize(m.Key, new System.Text.Json.JsonSerializerOptions(AppConfig.JsonOptions) { WriteIndented = false })},
  ""Control"": ""{m.Control}"",
  ""Activation"": ""{m.Activation}"",
  ""LoopCount"": integer (1 = play once, 0 = repeat until stopped),
  ""Condition"": ""{m.Condition}"",
  ""Steps"": [
    {{
      ""Control"": one of: {controls},
      ""Percent"": integer 1..100 (only for sticks and triggers: how far they are pushed),
      ""DelayMs"": integer 0..60000 (wait before this step; ignored when WithPrevious is true),
      ""HoldMs"": integer 1..60000 (how long the input is held),
      ""UntilReleased"": boolean (true = keep holding until the macro stops; HoldMs is ignored),
      ""WithPrevious"": boolean (true = starts at the same moment as the step above)
    }}
  ]
}}

Keep Source, Key, Control, Activation and Condition exactly as given above.
Typical timings: button taps 30-60 ms, holds 150-500 ms, waits between steps 10-80 ms.

What the macro should do:
---
{(string.IsNullOrWhiteSpace(m.Description) ? m.Name : m.Description)}
---";
        try
        {
            Clipboard.SetText(prompt);
            CopiedNotice.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            PemMessage.Show(Loc.T("S.Msg.ClipboardFailed") + "\n\n" + ex.Message, Loc.T("S.Nav.Macros"), PemMessageKind.Error);
        }
    }
}
