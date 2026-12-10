using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using CodKbmBridge.Mapping;
using CodKbmBridge.Models;
using CodKbmBridge.Services;
using CodKbmBridge.Views;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;

namespace CodKbmBridge.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly BridgeService _bridge;
    private readonly MacroLibrary _macroLib;
    private readonly DispatcherTimer _liveTimer;
    private readonly DispatcherTimer _saveTimer;
    private readonly DispatcherTimer _statusTimer;
    private bool _loadingSettings;

    public MacroLibrary MacroLibrary => _macroLib;
    public ObservableCollection<RateOption> PollingOptions { get; } = new();
    public ObservableCollection<RateOption> OutputOptions { get; } = new();

    public ObservableCollection<ProfileViewModel> Profiles { get; } = new();
    public ObservableCollection<MouseItem> Mice { get; } = new();
    public ObservableCollection<ControlRow> ControlRows { get; } = new();
    public ObservableCollection<LanguageOption> Languages { get; } = new()
    {
        new LanguageOption("English",            "en"),
        new LanguageOption("Português (Brasil)", "pt-BR"),
    };

    [ObservableProperty] private ProfileViewModel? activeProfile;
    [ObservableProperty] private MouseItem? selectedMouse;
    [ObservableProperty] private bool armed;
    [ObservableProperty] private string armedText = "";
    [ObservableProperty] private string toggleKeyName = "HOME";
    [ObservableProperty] private string lastInputText = "—";
    [ObservableProperty] private PadBrand paletteBrand;
    [ObservableProperty] private LanguageOption? selectedLanguage;
    [ObservableProperty] private bool startMinimizedToTray;
    [ObservableProperty] private string selectedNav = "Controller";
    [ObservableProperty] private bool active;
    [ObservableProperty] private string activeText = "";
    [ObservableProperty] private bool passUnboundKeys;
    [ObservableProperty] private bool activateOnStart;
    [ObservableProperty] private bool trayNoticeOnClose;
    [ObservableProperty] private bool debugMode;
    [ObservableProperty] private CloseAction closeAction;
    [ObservableProperty] private RateOption? selectedPolling;
    [ObservableProperty] private RateOption? selectedOutputRate;
    [ObservableProperty] private string pollingStatusText = "";
    [ObservableProperty] private bool armSound;

    // Short notice after a change was saved: whether it already works, or what else to do.
    [ObservableProperty] private string noticeText = "";
    [ObservableProperty] private bool noticeVisible;
    [ObservableProperty] private bool noticeNeedsAction;
    private readonly DispatcherTimer _noticeTimer = new() { Interval = TimeSpan.FromSeconds(4.5) };
    private string? _lastProfileChange;

    // Saved response curves (built-in first) for the Aim page.
    public ObservableCollection<CurveChoice> CurveChoices { get; } = new();
    [ObservableProperty] private CurveChoice? selectedCurveChoice;
    [ObservableProperty] private string newCurveName = "";

    // Recommended game settings window: "same aim speed at another DPI".
    [ObservableProperty] private DpiCalculator? dpiCalc;

    [ObservableProperty] private short liveLeftX, liveLeftY, liveRightX, liveRightY;
    [ObservableProperty] private byte  liveLT, liveRT;
    [ObservableProperty] private ushort liveButtons;

    public string VersionText { get; } = MakeVersionText();

    public MainViewModel(BridgeService bridge, MacroLibrary macros)
    {
        _bridge = bridge;
        _macroLib = macros;
        Requirements = new RequirementsViewModel(bridge, () => LocalizationService.Current);
        Requirements.NavigateRequested += () => SelectedNav = "Settings";

        LoadProfiles();

        LocalizationService.LanguageChanged += () =>
        {
            UpdateArmedText();
            RefreshControlRows();
            RelabelMice();
            BuildRateOptions();
            UpdatePollingStatus();
            LoadSavedCurves();
            DpiCalc?.Refresh();
            foreach (var p in Profiles) p.RefreshTexts();
            OnPropertyChanged(nameof(DefaultProfileText));
        };

        LoadMice();
        LoadSettings();
        LoadSavedCurves();
        UpdateArmedText();
        RefreshControlRows();

        bridge.ArmedChanged += a => App.UiInvoke(() => { Armed = a; UpdateArmedText(); });
        bridge.ActiveChanged += a => App.UiInvoke(() =>
        {
            Active = a;
            if (!a) Armed = false;
            if (a) LoadMice();   // turning on finds the saved mouse again (its number can change)
            UpdateArmedText();
            App.Tray?.Relabel();
            _ = Requirements.CheckAsync();
        });
        bridge.ProfileChanged += p => App.UiInvoke(() =>
        {
            var vm = Profiles.FirstOrDefault(v => v.Model == p);
            if (vm is not null && vm != ActiveProfile) ActiveProfile = vm;
        });
        bridge.InputObserved += t => App.UiInvoke(() => LastInputText = DescribeInput(t.Kind, t.Code, t.Down));

        _liveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _liveTimer.Tick += (_, _) =>
        {
            var s = bridge.SnapshotPad();
            LiveLeftX = s.LeftStickX; LiveLeftY = s.LeftStickY;
            LiveRightX = s.RightStickX; LiveRightY = s.RightStickY;
            LiveLT = s.LeftTrigger; LiveRT = s.RightTrigger;
            LiveButtons = s.Buttons;
        };

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            _bridge.Config.Save();
            NotifyProfileSaved();
        };

        _noticeTimer.Tick += (_, _) => { _noticeTimer.Stop(); NoticeVisible = false; };

        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _statusTimer.Tick += (_, _) => UpdatePollingStatus();
        _statusTimer.Start();
    }

    private void LoadProfiles()
    {
        Profiles.Clear();
        foreach (var p in _bridge.Config.Profiles)
            Profiles.Add(Track(new ProfileViewModel(p)));
        ActiveProfile = Profiles.FirstOrDefault(p => p.Name == _bridge.Config.ActiveProfileName) ?? Profiles.First();
        PaletteBrand = ActiveProfile.Brand;
        UpdateDefaultFlags();
    }

    // Reads every app-level setting from the config into the page properties.
    private void LoadSettings()
    {
        var c = _bridge.Config;
        _loadingSettings = true;
        SelectedLanguage = Languages.FirstOrDefault(l => l.Code == c.Language) ?? Languages[0];
        StartMinimizedToTray = c.StartMinimizedToTray;
        ToggleKeyName = DescribeToggleKey(c.ToggleScanCode, c.ToggleIsExtended);
        PassUnboundKeys = c.PassUnboundKeys;
        ActivateOnStart = c.ActivateOnStart;
        TrayNoticeOnClose = c.TrayNoticeOnClose;
        CloseAction = c.CloseAction;
        DebugMode = c.DebugMode;
        ArmSound = c.ArmSound;
        Active = _bridge.Active;
        Armed = _bridge.Armed;
        BuildRateOptions();
        _loadingSettings = false;
        UpdatePollingStatus();
    }

    // The live preview only runs while the window is on screen.
    public void SetLiveUpdates(bool on)
    {
        if (on) _liveTimer.Start(); else _liveTimer.Stop();
    }

    private ProfileViewModel Track(ProfileViewModel vm)
    {
        vm.Changed += ScheduleSave;
        vm.PropertyChanged += (s, e) =>
        {
            if (s is not ProfileViewModel p) return;
            if (e.PropertyName is not (nameof(ProfileViewModel.DisplayName) or nameof(ProfileViewModel.IsDefault)))
                _lastProfileChange = e.PropertyName;
            if (e.PropertyName == nameof(ProfileViewModel.Brand) && p == ActiveProfile)
            {
                PaletteBrand = p.Brand;
                RefreshControlRows();
            }
        };
        return vm;
    }

    private void ScheduleSave()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    public void SaveNow()
    {
        _saveTimer.Stop();
        _bridge.Config.Save();
    }

    private void UpdateArmedText()
    {
        ArmedText = Loc.T(!Active ? "S.Status.Off" : Armed ? "S.Status.Armed" : "S.Status.Disarmed");
        ActiveText = Loc.T(Active ? "S.Power.TurnOff" : "S.Power.TurnOn");
    }

    // ---- on / off -------------------------------------------------------------------

    [RelayCommand]
    private void ToggleActive()
    {
        if (_bridge.Active) _bridge.Deactivate();
        else App.TryActivate();
    }

    // ---- profiles ---------------------------------------------------------------

    partial void OnActiveProfileChanged(ProfileViewModel? value)
    {
        if (value is null) return;
        if (_bridge.Config.ActiveProfileName != value.Name || _bridge.ActiveProfile != value.Model)
            _bridge.SwitchProfile(value.Name);
        PaletteBrand = value.Brand;
        RefreshControlRows();
    }

    // Called by the Profiles page before a rename is committed.
    public bool IsNameFree(string name, ProfileViewModel self) =>
        !Profiles.Any(p => p != self && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    public void CommitRename(ProfileViewModel p, string newName)
    {
        newName = newName.Trim();
        if (newName.Length == 0 || !IsNameFree(newName, p)) return;
        bool wasActive = p == ActiveProfile;
        bool wasDefault = p.IsDefault;
        p.Name = newName;
        if (wasActive) _bridge.Config.ActiveProfileName = newName;
        if (wasDefault) _bridge.Config.DefaultProfileName = newName;
        SaveNow();
    }

    // The default profile is the one P.E.M opens with.
    [RelayCommand]
    private void ToggleDefaultProfile()
    {
        if (ActiveProfile is null) return;
        _bridge.Config.DefaultProfileName = ActiveProfile.IsDefault ? null : ActiveProfile.Name;
        UpdateDefaultFlags();
        SaveNow();
        ShowNotice(Loc.T(ActiveProfile.IsDefault ? "S.Notice.DefaultSet" : "S.Notice.DefaultCleared"), false);
    }

    private void UpdateDefaultFlags()
    {
        var d = _bridge.Config.DefaultProfileName;
        foreach (var p in Profiles)
            p.IsDefault = d is not null && string.Equals(p.Name, d, StringComparison.OrdinalIgnoreCase);
        OnPropertyChanged(nameof(DefaultProfileText));
    }

    public string DefaultProfileText =>
        _bridge.Config.DefaultProfileName is { } d && Profiles.Any(p => p.IsDefault)
            ? Loc.F("S.Profile.DefaultIs", d) : Loc.T("S.Profile.DefaultNone");

    private string UniqueName(string baseName)
    {
        string name = baseName;
        for (int i = 2; Profiles.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)); i++)
            name = $"{baseName} ({i})";
        return name;
    }

    [RelayCommand]
    private void AddProfile()
    {
        var p = DefaultProfile.BuildCod();
        p.Name = UniqueName(Loc.T("S.Profile.NewName"));
        p.AutoSwitchExe = null;
        _bridge.Config.Profiles.Add(p);
        var vm = Track(new ProfileViewModel(p));
        Profiles.Add(vm);
        ActiveProfile = vm;
        SaveNow();
    }

    [RelayCommand]
    private void DuplicateProfile()
    {
        if (ActiveProfile is null) return;
        var copy = JsonSerializer.Deserialize<Profile>(
            JsonSerializer.Serialize(ActiveProfile.Model, AppConfig.JsonOptions), AppConfig.JsonOptions)!;
        copy.Name = UniqueName(ActiveProfile.Name);
        copy.AutoSwitchExe = null;
        AppConfig.Migrate(copy);
        _bridge.Config.Profiles.Add(copy);
        var vm = Track(new ProfileViewModel(copy));
        Profiles.Add(vm);
        ActiveProfile = vm;
        SaveNow();
    }

    [RelayCommand]
    private void DeleteActiveProfile()
    {
        if (ActiveProfile is null) return;
        if (Profiles.Count <= 1)
        {
            PemMessage.Show(Loc.T("S.Msg.LastProfile"), Loc.T("S.Nav.Profiles"));
            return;
        }
        if (!PemMessage.Confirm(Loc.F("S.Msg.DeleteProfile", ActiveProfile.Name), Loc.T("S.Nav.Profiles"), Loc.T("S.Profile.Delete")))
            return;
        var toRemove = ActiveProfile;
        _bridge.Config.Profiles.Remove(toRemove.Model);
        Profiles.Remove(toRemove);
        if (toRemove.IsDefault) _bridge.Config.DefaultProfileName = null;
        ActiveProfile = Profiles.First();
        UpdateDefaultFlags();
        SaveNow();
    }

    [RelayCommand]
    private void ExportProfile()
    {
        if (ActiveProfile is null) return;
        var dlg = new SaveFileDialog { Filter = Loc.T("S.File.ProfileFilter") + "|*.json", FileName = ActiveProfile.Name + ".json" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(ActiveProfile.Model, AppConfig.JsonOptions));
        }
        catch (Exception ex)
        {
            PemMessage.Show(Loc.T("S.Msg.ExportFailed") + "\n\n" + ex.Message, Loc.T("S.Nav.Profiles"), PemMessageKind.Error);
        }
    }

    [RelayCommand]
    private void ImportProfile()
    {
        var dlg = new OpenFileDialog { Filter = Loc.T("S.File.ProfileFilter") + "|*.json" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var info = new FileInfo(dlg.FileName);
            if (info.Length > 2 * 1024 * 1024) throw new InvalidDataException(Loc.T("S.Msg.FileTooLarge"));
            var p = JsonSerializer.Deserialize<Profile>(File.ReadAllText(dlg.FileName), AppConfig.JsonOptions)
                    ?? throw new InvalidDataException(Loc.T("S.Msg.FileEmpty"));
            AppConfig.Migrate(p);
            p.Name = UniqueName(string.IsNullOrWhiteSpace(p.Name) ? Path.GetFileNameWithoutExtension(dlg.FileName) : p.Name);
            _bridge.Config.Profiles.Add(p);
            var vm = Track(new ProfileViewModel(p));
            Profiles.Add(vm);
            ActiveProfile = vm;
            SaveNow();
        }
        catch (Exception ex)
        {
            PemMessage.Show(Loc.T("S.Msg.ImportFailed") + "\n\n" + ex.Message, Loc.T("S.Msg.ImportFailedTitle"), PemMessageKind.Error);
        }
    }

    // ---- binds ------------------------------------------------------------------

    public void OpenBindEditor(string groupKey)
    {
        if (ActiveProfile is null) return;
        var controls = ControlText.Group(groupKey);
        if (controls.Length == 0) return;
        var dlg = new BindListDialog(ActiveProfile.Model, controls,
                                     ControlText.GroupTitle(groupKey, ActiveProfile.Brand), ActiveProfile.Brand)
        {
            Owner = Application.Current.MainWindow,
        };
        if (dlg.ShowDialog() != true) return;
        dlg.ApplyTo(ActiveProfile.Model);
        _bridge.ReloadBinds();
        RefreshControlRows();
        SaveNow();
    }

    [RelayCommand] private void EditControl(string groupKey) => OpenBindEditor(groupKey);

    public void RefreshControlRows()
    {
        ControlRows.Clear();
        if (ActiveProfile is null) return;
        var p = ActiveProfile.Model;
        var losers = BindResolver.Losers(p.Binds);
        foreach (var c in PadControls.All)
        {
            ControlRows.Add(new ControlRow(
                c,
                ControlText.Name(c, ActiveProfile.Brand),
                ControlText.Role(c),
                ControlText.Keys(p, c, ActiveProfile.Brand),
                p.Binds.Any(b => b.Control == c && losers.ContainsKey(b))));
        }
        OnPropertyChanged(nameof(ControlRows));
    }

    // ---- mouse ------------------------------------------------------------------

    private void LoadMice()
    {
        var found = _bridge.ListMice();
        Mice.Clear();
        Mice.Add(new MouseItem(null, 0, Loc.T("S.Mouse.All")));
        foreach (var m in DescribeMice(found))
            Mice.Add(m);

        var c = _bridge.Config;
        var (match, device) = MouseSelection.Resolve(found, c.SelectedMouseHwid, c.SelectedMouseInstance);
        var savedName = c.SelectedMouseName ?? Loc.T("S.Mouse.Generic");
        MouseItem selected = match switch
        {
            MouseMatch.Exact or MouseMatch.OnlyOneOfType => Mice.First(x => x.Hwid is not null && x.Device == device),
            MouseMatch.AllOfType    => Placeholder(Loc.F("S.Mouse.SavedAmbiguous", savedName)),
            MouseMatch.NotConnected => Placeholder(Loc.F("S.Mouse.SavedMissing", savedName)),
            _                       => Mice[0],
        };
        MouseWarning = match switch
        {
            MouseMatch.AllOfType    => Loc.T("S.Mouse.WarnAmbiguous"),
            MouseMatch.NotConnected => Loc.T("S.Mouse.WarnMissing"),
            _ when found.Count > 0 && found.Any(m => m.Instance is null) && found.GroupBy(m => m.Hwid, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1)
                                    => Loc.T("S.Mouse.WarnUnidentified"),
            _                       => "",
        };

        _suppressMouseSave = true;
        SelectedMouse = selected;
        _suppressMouseSave = false;

        // Keeps the saved choice as it is: it is shown, not changed.
        MouseItem Placeholder(string text)
        {
            var item = new MouseItem(c.SelectedMouseHwid, 0, text, c.SelectedMouseInstance, c.SelectedMouseName, Placeholder: true);
            Mice.Insert(1, item);
            return item;
        }
    }

    [ObservableProperty] private string mouseWarning = "";

    // Exact names (each Interception device matched to its Windows device); names shared
    // by several devices get the USB port, or a number when the port does not tell either.
    public static List<MouseItem> DescribeMice(IReadOnlyList<MouseDevice> found)
    {
        var byType = DeviceNames.Resolve(found.Where(m => m.Instance is null).Select(m => m.Hwid));
        var described = found.Select(m =>
            m.Instance is not null && DeviceNames.DescribeInstance(m.Instance, m.Hwid) is { } d
                ? (d.Name, d.Port)
                : (DeviceNames.Display(m.Hwid, byType), (int?)null)).ToList();
        var labels = DeviceNames.Label(described, Loc.T("S.Mouse.Port"), Loc.T("S.Mouse.Slot"));
        return found.Select((m, i) => new MouseItem(m.Hwid, m.Device, labels[i], m.Instance, described[i].Item1)).ToList();
    }

    private void RelabelMice()
    {
        if (Mice.Count > 0 && Mice[0].Hwid is null)
        {
            var wasSelected = SelectedMouse == Mice[0];
            _suppressMouseSave = true;
            Mice[0] = new MouseItem(null, 0, Loc.T("S.Mouse.All"));
            if (wasSelected) SelectedMouse = Mice[0];
            _suppressMouseSave = false;
        }
    }

    private bool _suppressMouseSave;

    partial void OnSelectedMouseChanged(MouseItem? value)
    {
        if (value is null || _suppressMouseSave || value.Placeholder) return;
        _bridge.SelectMouse(value.Hwid is null ? null : new MouseDevice(value.Device, value.Hwid, value.Instance), value.Name);
        MouseWarning = "";
        // The placeholder of a mouse that was not found is gone once another one is picked.
        foreach (var p in Mice.Where(x => x.Placeholder).ToList()) Mice.Remove(p);
    }

    [RelayCommand] private void RefreshMice() => LoadMice();

    // Opens the "move your mouse" finder; it needs P.E.M on to see the mice move.
    [RelayCommand]
    private void FindMouse()
    {
        if (!_bridge.Active)
        {
            if (!PemMessage.Confirm(Loc.T("S.FindMouse.NeedOn"), Loc.T("S.FindMouse.Title"), Loc.T("S.Power.TurnOn"), PemMessageKind.Info))
                return;
            if (!App.TryActivate()) return;
        }
        var dlg = new FindMouseDialog(_bridge) { Owner = Application.Current.MainWindow };
        if (dlg.ShowDialog() != true || dlg.Chosen is null) return;
        LoadMice();
        var pick = Mice.FirstOrDefault(x => !x.Placeholder && x.Hwid is not null && x.Device == dlg.Chosen.Device &&
                                            string.Equals(x.Hwid, dlg.Chosen.Hwid, StringComparison.OrdinalIgnoreCase));
        if (pick is not null)
        {
            if (pick == SelectedMouse) OnSelectedMouseChanged(pick);   // same item: still save it as exact
            else SelectedMouse = pick;
        }
    }

    // ---- polling rate and controller update rate -------------------------------------

    private static readonly int[] PollingRates = { 125, 250, 500, 1000, 2000, 4000, 8000 };
    private static readonly int[] OutputRates = { 125, 250, 500, 1000 };

    private void BuildRateOptions()
    {
        var c = _bridge.Config;
        bool was = _loadingSettings;
        _loadingSettings = true;
        PollingOptions.Clear();
        PollingOptions.Add(new RateOption(0, Loc.T("S.Rate.AutoMeasure")));
        foreach (var hz in PollingRates) PollingOptions.Add(new RateOption(hz, $"{hz} Hz"));
        SelectedPolling = PollingOptions.FirstOrDefault(o => o.Hz == c.MousePollingHz) ?? PollingOptions[0];

        OutputOptions.Clear();
        OutputOptions.Add(new RateOption(0, Loc.T("S.Rate.AutoMatch")));
        foreach (var hz in OutputRates) OutputOptions.Add(new RateOption(hz, Loc.F("S.Rate.PerSecond", hz)));
        if (c.OutputRateHz > 0 && OutputOptions.All(o => o.Hz != c.OutputRateHz))
            OutputOptions.Add(new RateOption(c.OutputRateHz, Loc.F("S.Rate.PerSecond", c.OutputRateHz)));
        SelectedOutputRate = OutputOptions.FirstOrDefault(o => o.Hz == c.OutputRateHz) ?? OutputOptions[0];
        _loadingSettings = was;
    }

    partial void OnSelectedPollingChanged(RateOption? value)
    {
        if (value is null || _loadingSettings) return;
        _bridge.Config.MousePollingHz = value.Hz;
        _bridge.Config.Save();
        UpdatePollingStatus();
        NoticeApplied();
    }

    partial void OnSelectedOutputRateChanged(RateOption? value)
    {
        if (value is null || _loadingSettings) return;
        _bridge.Config.OutputRateHz = value.Hz;
        _bridge.Config.Save();
        UpdatePollingStatus();
        NoticeApplied();
    }

    private void UpdatePollingStatus()
    {
        int measured = _bridge.MeasuredPollingHz;
        string m = !_bridge.Active ? Loc.T("S.Rate.MeasuredOff")
                 : measured > 0 ? Loc.F("S.Rate.Measured", measured)
                 : Loc.T("S.Rate.MeasuredWaiting");
        PollingStatusText = m + "\n" + Loc.F("S.Rate.InUse", _bridge.EffectivePollingHz, _bridge.EffectiveOutputHz);
    }

    // ---- settings ---------------------------------------------------------------

    partial void OnSelectedLanguageChanged(LanguageOption? value)
    {
        if (value is null || value.Code == LocalizationService.Current && _bridge.Config.Language == value.Code) return;
        LocalizationService.Apply(value.Code);
        _bridge.Config.Language = value.Code;
        _bridge.Config.Save();
        if (!_loadingSettings) ShowNotice(Loc.T("S.Notice.LanguageApplied"), false);
    }

    partial void OnStartMinimizedToTrayChanged(bool value)
    {
        _bridge.Config.StartMinimizedToTray = value;
        _bridge.Config.Save();
        if (!_loadingSettings) ShowNotice(Loc.T("S.Notice.NextStart"), false);
    }

    partial void OnPassUnboundKeysChanged(bool value)
    {
        OnPropertyChanged(nameof(BlockUnboundKeys));
        SaveSetting(c => c.PassUnboundKeys = value, "S.Notice.Applied");
    }

    public bool BlockUnboundKeys
    {
        get => !PassUnboundKeys;
        set { if (value) PassUnboundKeys = false; }
    }
    partial void OnActivateOnStartChanged(bool value)   => SaveSetting(c => c.ActivateOnStart = value, "S.Notice.NextStart");
    partial void OnTrayNoticeOnCloseChanged(bool value) => SaveSetting(c => c.TrayNoticeOnClose = value, "S.Notice.SettingSaved");
    partial void OnArmSoundChanged(bool value)
    {
        SaveSetting(c => c.ArmSound = value, "S.Notice.SettingSaved");
        if (value && !_loadingSettings) Services.ArmSound.Play(true);
    }
    partial void OnCloseActionChanged(CloseAction value)
    {
        OnPropertyChanged(nameof(IsCloseToTray));
        OnPropertyChanged(nameof(IsCloseExit));
        SaveSetting(c => c.CloseAction = value, "S.Notice.SettingSaved");
    }
    partial void OnDebugModeChanged(bool value)
    {
        DebugLog.Enabled = value;
        if (!value && SelectedNav == "Debug") SelectedNav = "Settings";
        SaveSetting(c => c.DebugMode = value, "S.Notice.SettingSaved");
    }

    public bool IsCloseToTray
    {
        get => CloseAction == CloseAction.MinimizeToTray;
        set { if (value) CloseAction = CloseAction.MinimizeToTray; }
    }
    public bool IsCloseExit
    {
        get => CloseAction == CloseAction.Exit;
        set { if (value) CloseAction = CloseAction.Exit; }
    }

    private void SaveSetting(Action<AppConfig> set, string? noticeKey = null)
    {
        if (_loadingSettings) return;
        set(_bridge.Config);
        _bridge.Config.Save();
        if (noticeKey == "S.Notice.Applied") NoticeApplied();
        else if (noticeKey is not null) ShowNotice(Loc.T(noticeKey), false);
    }

    // Called by the main window's close button: true = quit, false = hide to the tray, null = stay open.
    public bool? HandleWindowClose()
    {
        SaveNow();
        if (_bridge.Config.CloseAction == CloseAction.Exit)
            return PemMessage.Confirm(Loc.T("S.Close.ExitConfirm"), Loc.T("S.AppTitle"), Loc.T("S.Close.ExitYes")) ? true : null;
        if (_bridge.Config.TrayNoticeOnClose)
        {
            bool stop = PemMessage.ShowWithOptOut(Loc.T(_bridge.Active ? "S.Close.TrayNoticeOn" : "S.Close.TrayNoticeOff"),
                                                  Loc.T("S.Close.TrayTitle"), Loc.T("S.Close.DontShowAgain"));
            if (stop) TrayNoticeOnClose = false;
        }
        return false;
    }

    [RelayCommand] private void Nav(string tab) => SelectedNav = tab;

    // Drivers and files P.E.M needs; drives the "not ready" banner and the Requirements card.
    public RequirementsViewModel Requirements { get; }

    [RelayCommand]
    private void ToggleArmed()
    {
        if (!_bridge.Active) { App.TryActivate(); return; }
        _bridge.SetArmed(!_bridge.Armed);
    }

    // ---- user guide ----------------------------------------------------------------

    public static string GuidePath(string language) =>
        Path.Combine(AppContext.BaseDirectory, "Guide",
                     LocalizationService.Normalize(language) == "pt-BR" ? "PEM-Guide.pt-BR.html" : "PEM-Guide.en.html");

    [RelayCommand]
    private void OpenUserGuide()
    {
        var path = GuidePath(LocalizationService.Current);
        try
        {
            if (!File.Exists(path)) throw new FileNotFoundException(path);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            PemMessage.Show(Loc.T("S.Msg.GuideMissing") + "\n\n" + ex.Message, Loc.T("S.AppTitle"), PemMessageKind.Error);
        }
    }

    // ---- advanced: config file editor ---------------------------------------------------

    [RelayCommand]
    private void EditConfigJson()
    {
        SaveNow();
        var dlg = new JsonEditorWindow(Loc.T("S.Json.ConfigTitle"), Loc.T("S.Json.ConfigHint"), _bridge.Config.ToJson(),
                                       text => { AppConfig.FromJson(text); })
        {
            Owner = Application.Current.MainWindow,
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            ApplyConfig(AppConfig.FromJson(dlg.Text));
            DebugLog.Write("app", "config replaced from the editor");
            ShowNotice(Loc.T("S.Notice.ConfigApplied"), false);
        }
        catch (Exception ex)
        {
            PemMessage.Show(Loc.T("S.Json.ApplyFailed") + "\n\n" + ex.Message, Loc.T("S.Json.ConfigTitle"), PemMessageKind.Error);
        }
    }

    // Reads config.json and the macro folder again, for edits made outside P.E.M.
    // Unsaved changes in the window are dropped: the file on disk wins.
    [RelayCommand]
    private void ReloadConfigFromDisk()
    {
        _saveTimer.Stop();
        try
        {
            var info = new FileInfo(AppConfig.Path);
            if (!info.Exists) throw new FileNotFoundException(Loc.T("S.Reload.NoFile"), AppConfig.Path);
            if (info.Length > MaxConfigBytes) throw new InvalidDataException(Loc.T("S.Msg.FileTooLarge"));
            ApplyConfig(AppConfig.FromJson(File.ReadAllText(AppConfig.Path), readProfileFolder: true));
            App.Tray?.Relabel();
            DebugLog.Write("app", "config, profiles and macros reloaded from disk");
            int skipped = _macroLib.LoadErrors.Count + ProfileFolder.LoadErrors.Count;
            ShowNotice(skipped > 0 ? Loc.F("S.Notice.ReloadedWithErrors", skipped) : Loc.T("S.Notice.Reloaded"), skipped > 0);
            if (ProfileFolder.LoadErrors.Count > 0) App.ShowSkippedProfiles();
        }
        catch (Exception ex)
        {
            PemMessage.Show(Loc.T("S.Reload.Failed") + "\n\n" + ex.Message, Loc.T("S.Reload.Title"), PemMessageKind.Error);
        }
    }

    private const long MaxConfigBytes = 8 * 1024 * 1024;

    // Replaces the running config with another one and refreshes every page from it.
    private void ApplyConfig(AppConfig fresh)
    {
        _bridge.Config.CopyFrom(fresh);
        _bridge.Config.Save();
        LocalizationService.Apply(_bridge.Config.Language!);
        DebugLog.Enabled = _bridge.Config.DebugMode;
        _bridge.ReloadConfig();
        LoadProfiles();
        LoadMice();
        LoadSettings();
        LoadSavedCurves();
        RefreshControlRows();
        _macroLib.MigrateFromProfiles();
        _bridge.Config.Save();
        _macroLib.Load();
        ConfigReloaded?.Invoke();
        _lastProfileChange = null;
    }

    // ---- change notices -------------------------------------------------------------

    public void ShowNotice(string text, bool needsAction)
    {
        NoticeText = text;
        NoticeNeedsAction = needsAction;
        NoticeVisible = true;
        _noticeTimer.Stop();
        _noticeTimer.Interval = TimeSpan.FromSeconds(needsAction ? 8 : 4.5);
        _noticeTimer.Start();
    }

    [RelayCommand] private void HideNotice() { _noticeTimer.Stop(); NoticeVisible = false; }

    // After a profile edit was written to disk: says whether it already works.
    private void NotifyProfileSaved()
    {
        var what = _lastProfileChange;
        _lastProfileChange = null;
        switch (what)
        {
            case nameof(ProfileViewModel.DeadzoneMin):
            case nameof(ProfileViewModel.DeadzoneMax):
            case nameof(ProfileViewModel.DeadzoneCircular):
                ShowNotice(Loc.T("S.Notice.Deadzone"), true);
                break;
            case nameof(ProfileViewModel.AutoSwitchExe):
                ShowNotice(Loc.T("S.Notice.AutoSwitch"), false);
                break;
            default:
                NoticeApplied();
                break;
        }
    }

    private void NoticeApplied() =>
        ShowNotice(Loc.T(_bridge.Active ? "S.Notice.Applied" : "S.Notice.SavedOff"), false);

    // ---- saved response curves ---------------------------------------------------------

    private void LoadSavedCurves()
    {
        var keep = SelectedCurveChoice?.Name;
        CurveChoices.Clear();
        CurveChoices.Add(new CurveChoice(Loc.T("S.Curve.BuiltInSqrt"), BuiltInSqrtName, Curve.SquareRootPoints(), true));
        foreach (var c in _bridge.Config.SavedCurves)
            CurveChoices.Add(new CurveChoice(c.Name, c.Name, c.Points, false));
        SelectedCurveChoice = CurveChoices.FirstOrDefault(c => c.Name == keep) ?? CurveChoices[0];
    }

    private const string BuiltInSqrtName = "\u0001sqrt";

    [RelayCommand]
    private void LoadSelectedCurve()
    {
        if (ActiveProfile is null || SelectedCurveChoice is not { } choice) return;
        _lastProfileChange = null;
        ActiveProfile.LoadCurvePoints(choice.Points);
        if (!choice.BuiltIn) NewCurveName = choice.Name;
    }

    [RelayCommand]
    private void SaveCurrentCurve()
    {
        if (ActiveProfile is null) return;
        var title = Loc.T("S.Curve.SavedTitle");
        var name = (NewCurveName ?? "").Trim();
        if (name.Length == 0)
        {
            PemMessage.Show(Loc.T("S.Curve.NeedName"), title, PemMessageKind.Warning);
            return;
        }
        if (name.Length > SavedCurve.MaxNameLength) name = name[..SavedCurve.MaxNameLength].TrimEnd();

        var points = ActiveProfile.Model.LookCurve.Points;
        var candidate = new SavedCurve { Name = name, Points = Curve.Copy(points) };
        if (!candidate.IsUsable)
        {
            PemMessage.Show(Loc.T("S.Curve.CannotSave"), title, PemMessageKind.Warning);
            return;
        }

        var list = _bridge.Config.SavedCurves;
        int existing = list.FindIndex(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
        if (existing >= 0)
        {
            if (!PemMessage.Confirm(Loc.F("S.Curve.Overwrite", list[existing].Name), title, Loc.T("S.Curve.OverwriteYes")))
                return;
            list[existing] = candidate;
        }
        else
        {
            if (list.Count >= SavedCurve.MaxCount)
            {
                PemMessage.Show(Loc.F("S.Curve.TooMany", SavedCurve.MaxCount), title, PemMessageKind.Warning);
                return;
            }
            list.Add(candidate);
        }
        SaveNow();
        LoadSavedCurves();
        SelectedCurveChoice = CurveChoices.FirstOrDefault(c => !c.BuiltIn && c.Name == candidate.Name) ?? SelectedCurveChoice;
        ShowNotice(Loc.F("S.Notice.CurveSaved", candidate.Name), false);
    }

    [RelayCommand]
    private void DeleteSelectedCurve()
    {
        if (SelectedCurveChoice is not { BuiltIn: false } choice) return;
        if (!PemMessage.Confirm(Loc.F("S.Curve.DeleteConfirm", choice.Name), Loc.T("S.Curve.SavedTitle"), Loc.T("S.Curve.Delete")))
            return;
        _bridge.Config.SavedCurves.RemoveAll(c => c.Name == choice.Name);
        SaveNow();
        SelectedCurveChoice = null;
        LoadSavedCurves();
    }

    partial void OnSelectedCurveChoiceChanged(CurveChoice? value) =>
        OnPropertyChanged(nameof(CanDeleteSelectedCurve));

    public bool CanDeleteSelectedCurve => SelectedCurveChoice is { BuiltIn: false };

    [RelayCommand]
    private void ShowCurveGuide()
    {
        var w = new CurveGuideWindow { Owner = Application.Current.MainWindow };
        w.ShowDialog();
    }

    public event Action? ConfigReloaded;

    public ushort ToggleScanCodeRaw => _bridge.Config.ToggleScanCode;
    public bool ToggleExtendedRaw => _bridge.Config.ToggleIsExtended;

    [RelayCommand]
    private void CaptureToggleKey()
    {
        var dlg = new CaptureDialog(Loc.T("S.Capture.ToggleTitle")) { Owner = Application.Current.MainWindow, KeyboardOnly = true };
        if (dlg.ShowDialog() != true || dlg.Captured is null) return;
        if (dlg.Captured.Kind != InputKind.Key)
        {
            PemMessage.Show(Loc.T("S.Msg.ToggleMustBeKey"), Loc.T("S.AppTitle"), PemMessageKind.Warning);
            return;
        }
        _bridge.Config.ToggleScanCode   = (ushort)(dlg.Captured.Code & 0xFF);
        _bridge.Config.ToggleIsExtended = (dlg.Captured.Code & KeyNames.Extended) != 0;
        _bridge.Config.Save();
        ToggleKeyName = DescribeToggleKey(_bridge.Config.ToggleScanCode, _bridge.Config.ToggleIsExtended);
        App.Tray?.Relabel();
        NoticeApplied();
    }

    [RelayCommand]
    private void ShowOptimalSettings()
    {
        DpiCalc = new DpiCalculator(ActiveProfile?.Model.SensitivityX ?? SensitivityScale.Default,
                                    ActiveProfile?.Model.MouseDpi ?? SensitivityScale.DefaultDpi);
        var w = new OptimalSettingsWindow { Owner = Application.Current.MainWindow, DataContext = this };
        w.ShowDialog();
    }

    // Sets the active profile's sensitivity to the DPI calculator's result.
    [RelayCommand]
    private void ApplyDpiSensitivity()
    {
        if (ActiveProfile is null || DpiCalc is not { CanApply: true } calc) return;
        var p = ActiveProfile;
        double ratio = calc.Ratio;
        double yBefore = p.Model.SensitivityY;
        _lastProfileChange = null;
        p.SensitivityX = calc.Result.Rounded;
        // X and Y change by the same factor, so a different vertical speed keeps its proportion.
        if (!p.LinkSensitivity) p.SensitivityY = SensitivityScale.Clean(yBefore * ratio);
        int dpi = calc.NewDpi;
        p.MouseDpi = dpi;
        ShowNotice(Loc.F("S.Notice.DpiApplied", SensitivityScale.Format(p.Model.SensitivityX), dpi), true);
        // The calculator now starts from the new pair, so it reads "no change needed".
        calc.Sensitivity = p.Model.SensitivityX;
        calc.CurrentDpi = dpi;
    }

    [RelayCommand]
    private void ResetCurve()
    {
        if (ActiveProfile is null) return;
        ActiveProfile.Model.LookCurve.ResetToDefault();
        ActiveProfile.CurveEdited();
        ActiveProfile.NotifyChanged();
        CurveReset?.Invoke();
    }

    public event Action? CurveReset;

    [RelayCommand] private void SaveConfig() => SaveNow();

    public string ProfileFolderPath => ProfileFolder.Path;

    [RelayCommand]
    private void OpenProfileFolder()
    {
        try
        {
            SaveNow();      // the files show the current settings
            Directory.CreateDirectory(ProfileFolder.Path);
            System.Diagnostics.Process.Start("explorer.exe", ProfileFolder.Path);
        }
        catch { }
    }

    [RelayCommand]
    private void OpenConfigFolder()
    {
        try
        {
            Directory.CreateDirectory(AppConfig.Folder);
            System.Diagnostics.Process.Start("explorer.exe", AppConfig.Folder);
        }
        catch { }
    }

    // ---- text helpers -------------------------------------------------------------

    private static string DescribeInput(InputKind kind, ushort code, bool down)
    {
        var name = new InputTrigger { Kind = kind, Code = code }.Describe();
        return kind is InputKind.MouseWheelUp or InputKind.MouseWheelDown
            ? name
            : $"{name}  ·  {Loc.T(down ? "S.Mon.Down" : "S.Mon.Up")}";
    }

    public static string DescribeToggleKey(ushort code, bool extended) =>
        KeyNames.FromScan((ushort)(code | (extended ? KeyNames.Extended : 0)));

    private static string MakeVersionText()
    {
        var v = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);
        var info = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
        bool beta = info.Contains("beta", StringComparison.OrdinalIgnoreCase);
        return $"v{v.Major}.{v.Minor}.{Math.Max(v.Build, 0)}{(beta ? " BETA" : "")}";
    }
}

// Hwid null = "All mice". Instance = exact Windows device (null when not identified).
// Name = the device name without the port / number suffix. Placeholder = a saved mouse
// that is not connected or cannot be confirmed; it is shown, never saved.
public sealed record MouseItem(string? Hwid, int Device, string Display, string? Instance = null, string? Name = null,
                               bool Placeholder = false)
{
    public override string ToString() => Display;
}

// One entry of the Aim page's saved-curve list; BuiltIn entries come with P.E.M and cannot be deleted.
public sealed record CurveChoice(string Display, string Name, List<CurvePoint> Points, bool BuiltIn)
{
    public override string ToString() => Display;
}

public sealed record RateOption(int Hz, string Name)
{
    public override string ToString() => Name;
}

public sealed record LanguageOption(string DisplayName, string Code)
{
    public override string ToString() => DisplayName;
}

public sealed record ControlRow(PadControl Control, string Name, string Role, string Keys, bool HasConflict)
{
    public string GroupKey => Control.ToString();
    public bool HasRole => Role.Length > 0;
}
