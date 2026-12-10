using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CodKbmBridge.Services;
using CodKbmBridge.Views;

namespace CodKbmBridge.ViewModels;

// One line of the Requirements card.
public sealed partial class RequirementRow : ObservableObject
{
    public RequirementRow(string part, string nameKey, string whatKey, bool manageable)
    {
        Part = part;
        NameKey = nameKey;
        WhatKey = whatKey;
        Manageable = manageable;
    }

    public string Part { get; }          // name the installer's /only= uses
    public string NameKey { get; }
    public string WhatKey { get; }
    public bool Manageable { get; }      // can be installed / removed from P.E.M

    [ObservableProperty] private string name = "";
    [ObservableProperty] private string what = "";
    [ObservableProperty] private ReqState state;
    [ObservableProperty] private string statusText = "";
    [ObservableProperty] private string detail = "";
    [ObservableProperty] private bool canInstall;
    [ObservableProperty] private bool canRemove;

    public bool IsGood => ReqReport.Works(State);
    partial void OnStateChanged(ReqState value) => OnPropertyChanged(nameof(IsGood));
}

// Checks what P.E.M needs, explains what is missing, and installs or removes the drivers
// through the installer copy kept with P.E.M.
public sealed partial class RequirementsViewModel : ObservableObject
{
    private readonly BridgeService _bridge;
    private readonly Func<string> _language;
    private DateTime _lastCheck = DateTime.MinValue;
    private bool _checking;

    public RequirementRow Vigem { get; } = new("vigem", "S.Req.Vigem.Name", "S.Req.Vigem.What", manageable: true);
    public RequirementRow Interception { get; } = new("interception", "S.Req.Interception.Name", "S.Req.Interception.What", manageable: true);
    public RequirementRow Dll { get; } = new("app", "S.Req.Dll.Name", "S.Req.Dll.What", manageable: false);
    public RequirementRow DotNet { get; } = new("dotnet", "S.Req.DotNet.Name", "S.Req.DotNet.What", manageable: false);
    public ObservableCollection<RequirementRow> Rows { get; }

    [ObservableProperty] private bool checkedOnce;
    [ObservableProperty] private bool isReady = true;
    [ObservableProperty] private string readinessText = "";
    [ObservableProperty] private string missingSummary = "";
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string busyText = "";

    public bool InstallerAvailable => SetupRunner.Available;
    public bool InstallerMissing => !SetupRunner.Available;
    public bool ShowBanner => CheckedOnce && !IsReady;
    public ReqReport? Last { get; private set; }

    public event Action? NavigateRequested;

    public RequirementsViewModel(BridgeService bridge, Func<string> language)
    {
        _bridge = bridge;
        _language = language;
        Rows = new ObservableCollection<RequirementRow> { Vigem, Interception, Dll, DotNet };
        LocalizationService.LanguageChanged += () => { if (Last is { } r) Apply(r); };
    }

    partial void OnCheckedOnceChanged(bool value) => OnPropertyChanged(nameof(ShowBanner));
    partial void OnIsReadyChanged(bool value) => OnPropertyChanged(nameof(ShowBanner));

    // Synchronous check for startup, before P.E.M decides whether to turn on.
    public ReqReport CheckNow()
    {
        var r = Requirements.Check(_bridge.Active);
        Apply(r);
        return r;
    }

    [RelayCommand]
    public async Task CheckAsync()
    {
        if (_checking) return;
        _checking = true;
        try { Apply(await Requirements.CheckAsync(_bridge.Active)); }
        finally { _checking = false; }
    }

    // Window activation: the player may have just installed something elsewhere.
    public void CheckSoon()
    {
        if (IsBusy || (DateTime.UtcNow - _lastCheck).TotalSeconds < 3) return;
        _ = CheckAsync();
    }

    private void Apply(ReqReport r)
    {
        Last = r;
        _lastCheck = DateTime.UtcNow;
        foreach (var row in Rows) { row.Name = Loc.T(row.NameKey); row.What = Loc.T(row.WhatKey); }
        Fill(Vigem, r.Vigem, "S.Req.Vigem.Missing", "S.Req.Vigem.Restart");
        Fill(Interception, r.Interception, "S.Req.Interception.Missing", "S.Req.Interception.Restart");
        Fill(Dll, r.Dll, "S.Req.Dll.Missing", "S.Req.Dll.Broken");
        DotNet.State = ReqState.Ok;
        DotNet.StatusText = Loc.T("S.Req.State.Ok");
        DotNet.Detail = Loc.F("S.Req.DotNet.Detail", Environment.Version.ToString());

        IsReady = r.Ready;
        ReadinessText = Loc.T(r.Ready ? "S.Req.Ready" : "S.Req.NotReady");
        MissingSummary = string.Join(", ", Rows.Where(x => !x.IsGood).Select(x => Loc.T(x.NameKey)));
        CheckedOnce = true;
    }

    private void Fill(RequirementRow row, ReqState s, string missingKey, string troubleKey)
    {
        row.State = s;
        row.StatusText = Loc.T(s switch
        {
            ReqState.Ok             => "S.Req.State.Ok",
            ReqState.Missing        => "S.Req.State.Missing",
            ReqState.RestartNeeded  => "S.Req.State.Restart",
            ReqState.RemovalPending => "S.Req.State.RemovalPending",
            _                       => "S.Req.State.Broken",
        });
        row.Detail = s switch
        {
            ReqState.Ok             => "",
            ReqState.Missing        => Loc.T(missingKey),
            ReqState.RemovalPending => Loc.T("S.Req.RemovalPending"),
            _                       => Loc.T(troubleKey),
        };
        bool installed = s is ReqState.Ok or ReqState.RestartNeeded;
        row.CanInstall = row.Manageable && InstallerAvailable && !installed;
        row.CanRemove = row.Manageable && InstallerAvailable && installed;
    }

    [RelayCommand]
    private void ShowRequirements() => NavigateRequested?.Invoke();

    [RelayCommand]
    private void OpenInstaller()
    {
        if (!SetupRunner.Available) { PemMessage.Show(Loc.T("S.Req.NoInstaller"), Loc.T("S.Req.Title"), PemMessageKind.Warning); return; }
        try { SetupRunner.OpenWindow(); }
        catch (Exception ex) { PemMessage.Show(ex.Message, Loc.T("S.Req.Title"), PemMessageKind.Error); }
    }

    [RelayCommand]
    private Task InstallPart(RequirementRow? row) => RunPartAsync(row, install: true);

    [RelayCommand]
    private Task RemovePart(RequirementRow? row) => RunPartAsync(row, install: false);

    private async Task RunPartAsync(RequirementRow? row, bool install)
    {
        if (row is null || !row.Manageable || IsBusy) return;
        var name = Loc.T(row.NameKey);
        if (!SetupRunner.Available) { PemMessage.Show(Loc.T("S.Req.NoInstaller"), Loc.T("S.Req.Title"), PemMessageKind.Warning); return; }
        if (!install && !PemMessage.Confirm(Loc.T(row.Part == "vigem" ? "S.Req.Confirm.Vigem" : "S.Req.Confirm.Interception"),
                                            Loc.T("S.Req.Title"), Loc.T("S.Req.Remove"), PemMessageKind.Warning))
            return;

        // A driver must not disappear under a running controller or input filter.
        if (_bridge.Active) _bridge.Deactivate();

        IsBusy = true;
        BusyText = Loc.F(install ? "S.Req.Busy.Install" : "S.Req.Busy.Remove", name);
        int code;
        try { code = await SetupRunner.RunPartAsync(install, row.Part, _language()); }
        catch (Exception ex)
        {
            DebugLog.Write("req", "installer failed to run: " + ex.Message);
            code = -1;
        }
        finally { IsBusy = false; }

        await CheckAsync();
        var (key, kind) = code switch
        {
            0    => ("S.Req.Done", PemMessageKind.Info),
            3010 => ("S.Req.DoneRestart", PemMessageKind.Info),
            2    => ("S.Req.NothingDone", PemMessageKind.Warning),
            3    => ("S.Req.InstallerOpen", PemMessageKind.Warning),
            _    => ("S.Req.Failed", PemMessageKind.Error),
        };
        PemMessage.Show(Loc.F(key, name, code), Loc.T("S.Req.Title"), kind);
    }

    // Names of what is missing, for "cannot turn on" messages.
    public IReadOnlyList<string> MissingNames() => Rows.Where(x => !x.IsGood).Select(x => Loc.T(x.NameKey)).ToList();
}
