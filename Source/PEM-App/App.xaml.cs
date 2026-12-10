using System;
using System.Windows;
using System.Windows.Controls;
using CodKbmBridge.Services;
using CodKbmBridge.ViewModels;
using CodKbmBridge.Views;

namespace CodKbmBridge;

public partial class App : Application
{
    public static BridgeService Bridge { get; private set; } = null!;
    public static TrayApp       Tray   { get; private set; } = null!;
    public static MainViewModel MainVm { get; private set; } = null!;
    public static MacroLibrary  Macros { get; private set; } = null!;
    internal static AppConfig?  StartupConfig { get; set; }

    static App()
    {
        // Beginner tooltips are long: keep them up while the pointer stays, and show them quickly.
        ToolTipService.ShowDurationProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(60000));
        ToolTipService.InitialShowDelayProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(350));
    }

    public static void UiInvoke(Action a)
    {
        var app = Current;
        if (app is null) return;
        if (app.Dispatcher.CheckAccess()) a();
        else app.Dispatcher.BeginInvoke(a);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        try
        {
            var cfg = StartupConfig ?? AppConfig.LoadOrDefault();
            LocalizationService.Apply(cfg.Language!);
            DebugLog.Enabled = cfg.DebugMode;

            Bridge = new BridgeService(cfg);
            Safety.Register(Bridge);
            Bridge.ArmedChanged += armed => { if (Bridge.Config.ArmSound) ArmSound.Play(armed); };

            Macros = new MacroLibrary(cfg);
            Macros.Load();
            Macros.MigrateFromProfiles();
            cfg.Save();                       // the profiles no longer hold macros or macro binds
            Macros.EnsureDefaults();
            Bridge.SetMacros(Macros.Snapshot());
            Macros.Changed += () => Bridge.SetMacros(Macros.Snapshot());

            MainVm = new MainViewModel(Bridge, Macros);
            Tray = new TrayApp(Bridge);
            if (!cfg.StartMinimizedToTray) ShowMain();
            else Tray.ShowHiddenHint(firstTimeOnly: true);

            if (AppConfig.LoadError is not null)
                PemMessage.Show(Loc.F("S.Msg.ConfigBroken", AppConfig.Path + ".broken") + "\n\n" + AppConfig.LoadError,
                                Loc.T("S.AppTitle"), PemMessageKind.Warning);
            if (ProfileFolder.LoadErrors.Count > 0) ShowSkippedProfiles();

            // Missing drivers: stay off and show what is missing instead of an error.
            var req = MainVm.Requirements.CheckNow();
            if (!req.Ready)
            {
                DebugLog.Write("app", "not ready: " + string.Join(", ", MainVm.Requirements.MissingNames()));
                ShowMain();
            }
            else if (cfg.ActivateOnStart) TryActivate();
        }
        catch (Exception ex)
        {
            PemMessage.Show(Loc.T("S.Err.CouldNotStart") + "\n\n" + Describe(ex),
                            Loc.T("S.Msg.StartupErrorTitle"), PemMessageKind.Error);
            Shutdown(1);
        }
    }

    // Turns P.E.M on. A missing driver is reported and the app stays open, switched off.
    public static bool TryActivate()
    {
        if (MainVm is { } vm && !vm.Requirements.CheckNow().Ready)
        {
            PemMessage.Show(Loc.F("S.Req.CannotTurnOn", string.Join(", ", vm.Requirements.MissingNames())),
                            Loc.T("S.Req.Title"), PemMessageKind.Warning);
            vm.SelectedNav = "Settings";
            return false;
        }
        try
        {
            Bridge.Activate();
            return true;
        }
        catch (Exception ex)
        {
            if (MainVm is { } m) _ = m.Requirements.CheckAsync();
            DebugLog.Write("app", "turning on failed: " + ex.Message);
            PemMessage.Show(Loc.T("S.Err.CouldNotActivate") + "\n\n" + Describe(ex),
                            Loc.T("S.Msg.StartupErrorTitle"), PemMessageKind.Error);
            return false;
        }
    }

    private static string Describe(Exception ex)
    {
        var msg   = ex.Message ?? "";
        var inner = ex.InnerException?.Message ?? "";
        var flat  = (ex.GetType().Name + " " + msg + " | " + inner).ToLowerInvariant();

        string hint =
            flat.Contains("interception")                          ? Loc.T("S.Err.HintInterception") :
            flat.Contains("vigem") || flat.Contains("busnotfound") ? Loc.T("S.Err.HintVigem") :
            flat.Contains("xaml") || flat.Contains("baml")         ? Loc.T("S.Err.HintUi") :
                                                                     Loc.T("S.Err.HintUnknown");
        return ex.GetType().Name + ": " + msg + (string.IsNullOrEmpty(inner) ? "" : "\n\n" + inner) + "\n\n" + hint;
    }

    // Profile files that could not be read stay in the folder untouched; this says which.
    public static void ShowSkippedProfiles()
    {
        var list = string.Join("\n", System.Linq.Enumerable.Take(ProfileFolder.LoadErrors, 6)) +
                   (ProfileFolder.LoadErrors.Count > 6 ? "\n…" : "");
        PemMessage.Show(Loc.F("S.Msg.ProfilesSkipped", ProfileFolder.Path) + "\n\n" + list,
                        Loc.T("S.Nav.Profiles"), PemMessageKind.Warning);
    }

    public static void ShowMain()
    {
        var app = Current;
        if (app is null || MainVm is null) return;
        if (app.MainWindow is MainWindow existing)
        {
            existing.Show();
            if (existing.WindowState == WindowState.Minimized) existing.WindowState = WindowState.Normal;
            existing.Activate();
            return;
        }
        var w = new MainWindow { DataContext = MainVm };
        app.MainWindow = w;
        w.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { Tray?.Dispose(); } catch { }
        Safety.Shutdown();
        base.OnExit(e);
    }
}
