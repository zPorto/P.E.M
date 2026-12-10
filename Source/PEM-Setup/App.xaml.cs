using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace PEMSetup;

public partial class App : Application
{
    private static Mutex? _instance;

    // Command line: /install or /uninstall, /quiet (no window, no questions),
    // /keepdrivers (uninstall leaves ViGEmBus and Interception), /removeuserdata (uninstall also deletes
    // settings, profiles and the default macro folder), /dir=PATH, /lang=en|pt-BR.
    // /only=dotnet,vigem,interception,app limits /install or /uninstall to those parts.
    // /cleanup=PATH is added internally when the installed copy relaunches itself from %TEMP%.
    public static bool Quiet { get; private set; }
    public static bool UninstallMode { get; private set; }
    public static bool KeepDrivers { get; private set; }
    public static bool RemoveUserData { get; private set; }
    public static string? DirArg { get; private set; }
    public static string? LangArg { get; private set; }
    public static string? CleanupDir { get; private set; }
    // null = every part; otherwise only these (from /only=).
    public static HashSet<Component>? Only { get; private set; }
    // /only= was given but named nothing known: the run does nothing and exits with 2.
    public static bool OnlyInvalid { get; private set; }

    static App()
    {
        ToolTipService.ShowDurationProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(60000));
        ToolTipService.InitialShowDelayProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(350));
    }

    private static void ParseArgs(string[] args)
    {
        foreach (var raw in args)
        {
            var a = raw.Trim();
            if (a.Length < 2 || (a[0] != '/' && a[0] != '-')) continue;
            a = a[1..];
            int eq = a.IndexOf('=');
            var name = (eq < 0 ? a : a[..eq]).ToLowerInvariant();
            var value = eq < 0 ? null : a[(eq + 1)..].Trim().Trim('"');
            switch (name)
            {
                case "uninstall":   UninstallMode = true; break;
                case "install":     UninstallMode = false; break;
                case "quiet":
                case "silent":      Quiet = true; break;
                case "keepdrivers": KeepDrivers = true; break;
                case "removeuserdata": RemoveUserData = true; break;
                case "dir":         DirArg = value; break;
                case "lang":        LangArg = value is null ? null : Lang.Normalize(value); break;
                case "cleanup":     CleanupDir = value; break;
                case "only":        ParseOnly(value); break;
            }
        }
    }

    private static void ParseOnly(string? value)
    {
        Only = new HashSet<Component>();
        foreach (var part in (value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Components.TryParse(part, out var c)) Only.Add(c);
            else OnlyInvalid = true;
        }
        if (Only.Count == 0) OnlyInvalid = true;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ParseArgs(e.Args);
        Lang.Apply(LangArg ?? Lang.InitialLanguage());

        // The copy kept in <install>\Uninstall cannot delete itself: run from a temporary copy instead.
        if (CleanupDir is null && Maintenance.RunningFromInstalledCopy())
        {
            Shutdown(Maintenance.RelaunchFromTemp(e.Args));
            return;
        }

        _instance = new Mutex(true, @"Global\PEM.Setup.SingleInstance", out bool created);
        if (!created)
        {
            _instance.Dispose();
            _instance = null;
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            if (!Quiet) SetupDialog.Info(null, Lang.T("S.Msg.AlreadyRunning"), Lang.T("S.Msg.AlreadyRunningTitle"), warning: true);
            Shutdown(3);
            return;
        }

        var window = new MainWindow();
        if (Quiet)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Dispatcher.InvokeAsync(async () => Shutdown(await window.RunQuietAsync()));
        }
        else
        {
            window.Show();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { _instance?.ReleaseMutex(); } catch { }
        _instance?.Dispose();
        Maintenance.ScheduleCleanup();
        base.OnExit(e);
    }
}
