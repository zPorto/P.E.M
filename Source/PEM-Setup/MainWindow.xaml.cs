using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Ellipse = System.Windows.Shapes.Ellipse;
using Path = System.IO.Path;

namespace PEMSetup;

public partial class MainWindow : PemWindow
{
    private const string LogDir  = @"C:\ProgramData\PEM\Logs";
    private const string LogFile = @"C:\ProgramData\PEM\Logs\setup.log";
    private const string ManifestName = Maintenance.ManifestName;   // files this installer copied, for a clean uninstall
    private const string LangFileName = "pem.lang";       // read by PEM.exe for its default language
    private const string ShortcutName = "P.E.M.lnk";
    // The guide shortcut is named in the chosen language; uninstall removes both names.
    private static readonly string[] GuideShortcutNames = { "P.E.M - User Guide.lnk", "P.E.M - Guia do usuario.lnk" };
    private static string GuideShortcutName => Lang.Current == "pt-BR" ? GuideShortcutNames[1] : GuideShortcutNames[0];
    private static string GuideFile => Lang.Current == "pt-BR" ? "PEM-Guide.pt-BR.html" : "PEM-Guide.en.html";
    private static readonly string MacroDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "PEM", "Macros");
    private static readonly string UserDataDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PEM");
    private static readonly string DefaultDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PEM");

    private static readonly string SetupDir = Maintenance.SetupDir;
    // Started from Installed apps (the copy kept with P.E.M): it can only uninstall.
    private static bool UninstallOnly => App.CleanupDir is not null;
    private string FooterKey => UninstallOnly ? "S.Footer.Maintenance" : "S.Footer";
    private bool _logStarted;

    public MainWindow()
    {
        InitializeComponent();
        try { Directory.CreateDirectory(LogDir); } catch { }
        VersionText.Text = MakeVersionText();
        PathBox.Text = App.DirArg ?? RegisteredInstallDir() ?? DefaultDir;
        (Lang.Current == "pt-BR" ? LangPt : LangEn).IsChecked = true;
        // First step of a normal install: pick the language P.E.M will use.
        if (!App.Quiet && !UninstallOnly && !App.UninstallMode && App.LangArg is null)
        {
            (Lang.Current == "pt-BR" ? StepPt : StepEn).IsChecked = true;
            LangStep.Visibility = Visibility.Visible;
        }
        if (App.Only is { } only && !App.UninstallMode)
        {
            CbDotNet.IsChecked = only.Contains(Component.DotNet);
            CbVigem.IsChecked = only.Contains(Component.Vigem);
            CbInterception.IsChecked = only.Contains(Component.Interception);
            CbApp.IsChecked = only.Contains(Component.App);
        }
        if (UninstallOnly)
        {
            BtnInstall.Visibility = Visibility.Collapsed;
            PathBox.IsReadOnly = true;
            BtnBrowse.IsEnabled = false;
            foreach (var cb in new[] { CbDotNet, CbVigem, CbInterception, CbApp, CbStartMenu, CbDesktop })
                cb.IsEnabled = false;
        }
        FooterText.SetResourceReference(TextBlock.TextProperty, FooterKey);
        Loaded += async (_, _) =>
        {
            await RescanAsync();
            if (App.Quiet) return;
            if (App.OnlyInvalid) Inform(Lang.T("S.Msg.BadOnly"), warning: true);
            else if (App.Only is { } only) { if (App.UninstallMode) await RunOnlyAsync(only, confirm: true); }
            else if (App.UninstallMode && await UninstallAsync(confirm: true) is 0 or 3010 && UninstallOnly)
                Close();
        };
    }

    // /quiet: no window and no questions; the exit code is the result.
    // 0 = done, 3010 = done but Windows must restart, 1 = error, 2 = nothing done (bad input or P.E.M still open).
    // /only= runs just the parts it names.
    public Task<int> RunQuietAsync() =>
        App.OnlyInvalid      ? Task.FromResult(2)
        : App.Only is { } o  ? RunOnlyAsync(o, confirm: false)
        : App.UninstallMode  ? UninstallAsync(confirm: false)
        : InstallAsync();

    // 1 (failed) outranks 2 (nothing done), which outranks 3010 (restart needed), then 0.
    private static int Worse(int a, int b)
    {
        static int Rank(int c) => c switch { 1 => 3, 2 => 2, 3010 => 1, _ => 0 };
        return Rank(a) >= Rank(b) ? a : b;
    }

    private void Inform(string message, bool warning = false)
    {
        if (App.Quiet) Log(message.Replace("\n", " "));
        else SetupDialog.Info(this, message, Lang.T("S.Title"), warning);
    }

    private bool Ask(string message, string yesText, bool danger, bool quietAnswer) =>
        App.Quiet ? quietAnswer : SetupDialog.Confirm(this, message, Lang.T("S.Title"), yesText, danger);

    private static string MakeVersionText()
    {
        var info = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        info = info.Split('+')[0];
        var parts = info.Split('-', 2);
        var v = Version.TryParse(parts[0], out var ver) ? $"v{ver.Major}.{ver.Minor}.{Math.Max(ver.Build, 0)}" : "v" + parts[0];
        return parts.Length > 1 ? $"{v} {parts[1].ToUpperInvariant()}" : v;
    }

    // ---- language ------------------------------------------------------------

    private async void Lang_Checked(object sender, RoutedEventArgs e)
    {
        var code = sender == LangPt ? "pt-BR" : "en";
        if (code == Lang.Current) return;
        Lang.Apply(code);
        if (IsLoaded) await RescanAsync();   // status labels are set from code
    }

    private void StepLang_Checked(object sender, RoutedEventArgs e)
    {
        var code = sender == StepPt ? "pt-BR" : "en";
        (code == "pt-BR" ? LangPt : LangEn).IsChecked = true;   // applies it through Lang_Checked
    }

    private void StepContinue_Click(object sender, RoutedEventArgs e)
    {
        LangStep.Visibility = Visibility.Collapsed;
        Log(Lang.F("S.Log.Language", Lang.Current == "pt-BR" ? "Português (Brasil)" : "English"));
    }

    // ---- install location ----------------------------------------------------

    private static string? RegisteredInstallDir()
    {
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(Lang.RegistryKey);
            return k?.GetValue("InstallDir") is string s && s.Length > 0 ? s : null;
        }
        catch { return null; }
    }

    // A full local path that is not a drive root or a Windows folder; null if unusable.
    private static string? ValidInstallDir(string raw)
    {
        try
        {
            raw = raw.Trim().Trim('"');
            if (raw.Length == 0 || !Path.IsPathFullyQualified(raw)) return null;
            var full = Path.GetFullPath(raw).TrimEnd('\\');
            var root = Path.GetPathRoot(full);
            if (root is null || full.Length <= root.TrimEnd('\\').Length) return null;
            if (new DriveInfo(root).DriveType != DriveType.Fixed) return null;
            var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\');
            if (full.Equals(win, StringComparison.OrdinalIgnoreCase) ||
                full.StartsWith(win + "\\", StringComparison.OrdinalIgnoreCase)) return null;
            foreach (var sf in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
                if (full.Equals(Environment.GetFolderPath(sf).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return null;
            return full;
        }
        catch { return null; }
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var current = ValidInstallDir(PathBox.Text);
        var start = current is not null && Directory.Exists(Path.GetDirectoryName(current)) ? Path.GetDirectoryName(current) : null;
        var dlg = new OpenFolderDialog { Title = Lang.T("S.Path.PickTitle"), InitialDirectory = start ?? "" };
        if (dlg.ShowDialog(this) != true) return;
        var picked = dlg.FolderName;
        // Install into a PEM folder inside what was picked, unless a PEM folder was picked.
        if (!string.Equals(Path.GetFileName(picked.TrimEnd('\\')), "PEM", StringComparison.OrdinalIgnoreCase))
            picked = Path.Combine(picked, "PEM");
        PathBox.Text = picked;
        _ = RescanAsync();
    }

    private void PathBox_LostFocus(object sender, RoutedEventArgs e) => _ = RescanAsync();

    // ---- status ----------------------------------------------------------------

    private void Rescan_Click(object sender, RoutedEventArgs e) => _ = RescanAsync();

    private async Task RescanAsync()
    {
        foreach (var (pill, dot, lbl) in Pills()) Paint(pill, dot, lbl, null, Lang.T("S.Status.Checking"));
        var dir = ValidInstallDir(PathBox.Text);
        var r = await Task.Run(() => (dotnet: DotNetInstalled(), vigem: VigemInstalled(),
                                      inter: InterceptionInstalled(), app: InstalledAppVersion(dir)));
        Paint(PillDotNet, DotDotNet, LblDotNet, r.dotnet, null);
        Paint(PillVigem, DotVigem, LblVigem, r.vigem, null);
        Paint(PillInterception, DotInterception, LblInterception, r.inter, null);
        Paint(PillApp, DotApp, LblApp, r.app is not null,
              r.app is not null ? Lang.F("S.Status.InstalledVersion", r.app) : Lang.T("S.Status.NotInstalled"));
        UpdateItemButtons(Component.DotNet, r.dotnet, BtnDotNetAdd, BtnDotNetRemove, null);
        UpdateItemButtons(Component.Vigem, r.vigem, BtnVigemAdd, BtnVigemRemove, null);
        UpdateItemButtons(Component.Interception, r.inter, BtnInterceptionAdd, BtnInterceptionRemove, null);
        UpdateItemButtons(Component.App, r.app is not null, BtnAppAdd, BtnAppRemove, TxtAppAdd);
    }

    // Installed: Remove is offered (and Repair for the program). Missing: Install is offered,
    // disabled with an explanation when this copy of the installer does not carry that part.
    private void UpdateItemButtons(Component c, bool installed, Button add, Button remove, TextBlock? addText)
    {
        bool can = CanInstall(c);
        add.Visibility = !installed || c == Component.App ? Visibility.Visible : Visibility.Collapsed;
        add.IsEnabled = can;
        ToolTipService.SetShowOnDisabled(add, true);
        add.SetResourceReference(ToolTipProperty, !can ? "S.Tip.ItemUnavailable"
                                                  : installed ? "S.Tip.ItemRepair" : "S.Tip.ItemInstall");
        addText?.SetResourceReference(TextBlock.TextProperty, installed ? "S.Btn.ItemRepair" : "S.Btn.ItemInstall");
        remove.Visibility = installed ? Visibility.Visible : Visibility.Collapsed;
    }

    private IEnumerable<Button> ItemButtons() => new[]
    {
        BtnDotNetAdd, BtnDotNetRemove, BtnVigemAdd, BtnVigemRemove,
        BtnInterceptionAdd, BtnInterceptionRemove, BtnAppAdd, BtnAppRemove,
    };

    private static bool IsInstalled(Component c, string? dir) => c switch
    {
        Component.DotNet       => DotNetInstalled(),
        Component.Vigem        => VigemInstalled(),
        Component.Interception => InterceptionInstalled(),
        _                      => InstalledAppVersion(dir) is not null,
    };

    // Whether this copy of the installer carries what installing c needs. The copy kept
    // with an installed P.E.M has the driver installers but not the program files.
    private static bool CanInstall(Component c) => c switch
    {
        Component.DotNet       => true,   // downloaded through winget
        Component.Vigem        => FindAsset(Maintenance.VigemExe) is not null,
        Component.Interception => FindAsset(Maintenance.DriverExe) is not null,
        _                      => !UninstallOnly && Directory.Exists(PayloadDir()),
    };

    private static string? FindAsset(string fileName)
    {
        foreach (var path in new[] { Path.Combine(SetupDir, "assets", fileName), Path.Combine(SetupDir, fileName) })
            if (File.Exists(path)) return path;
        return null;
    }

    private IEnumerable<(Border, Ellipse, TextBlock)> Pills() => new[]
    {
        (PillDotNet, DotDotNet, LblDotNet), (PillVigem, DotVigem, LblVigem),
        (PillInterception, DotInterception, LblInterception), (PillApp, DotApp, LblApp),
    };

    // installed: true = green, false = orange, null = neutral (checking).
    private void Paint(Border pill, Ellipse dot, TextBlock label, bool? installed, string? text)
    {
        string bg = installed switch { true => "GoodDim", false => "WarnDim", _ => "Bg3" };
        string fg = installed switch { true => "Good", false => "Warn", _ => "Fg2" };
        pill.Background  = (Brush)FindResource(bg);
        dot.Fill         = (Brush)FindResource(fg);
        label.Foreground = (Brush)FindResource(installed is null ? "Fg1" : fg);
        label.Text = text ?? Lang.T(installed == true ? "S.Status.Installed" : "S.Status.Missing");
    }

    private static bool DotNetInstalled()
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                                   "dotnet", "shared", "Microsoft.WindowsDesktop.App");
            if (Directory.Exists(dir) && Directory.EnumerateDirectories(dir, "8.*").Any()) return true;
            using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App");
            return k?.GetValueNames().Any(n => n.StartsWith("8.", StringComparison.Ordinal)) == true;
        }
        catch { return false; }
    }

    private static bool VigemInstalled()
    {
        using var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\ViGEmBus");
        return k is not null;
    }

    // Interception registers its filter drivers as the "keyboard" and "mouse" services.
    private static bool InterceptionInstalled()
    {
        using var k1 = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\keyboard");
        using var k2 = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\mouse");
        return k1 is not null || k2 is not null;
    }

    private static bool Ds4WindowsInstalled() =>
        Directory.Exists(@"C:\Program Files\DS4Windows") ||
        Directory.Exists(@"C:\Program Files (x86)\DS4Windows");

    private static string? InstalledAppVersion(string? dir)
    {
        if (dir is null) return null;
        var exe = Path.Combine(dir, "PEM.exe");
        if (!File.Exists(exe)) return null;
        try
        {
            var v = FileVersionInfo.GetVersionInfo(exe);
            return (v.ProductVersion ?? v.FileVersion ?? "?").Split('+')[0];
        }
        catch { return "?"; }
    }

    // ---- log and busy state ---------------------------------------------------

    private void Log(string s)
    {
        if (!_logStarted) { LogBlock.Text = ""; _logStarted = true; }
        LogBlock.Text += (LogBlock.Text.Length > 0 ? "\n" : "") + s;
        LogScroll.ScrollToEnd();
        try { File.AppendAllText(LogFile, $"[{DateTime.Now:O}] {s}\n"); } catch { }
    }

    private bool IsBusy => Busy.Visibility == Visibility.Visible;

    private void SetBusy(bool busy, string? what = null)
    {
        Busy.Visibility = busy ? Visibility.Visible : Visibility.Hidden;
        Buttons.IsEnabled = !busy;
        PathBox.IsEnabled = !busy;
        LangEn.IsEnabled = LangPt.IsEnabled = !busy;
        foreach (var b in ItemButtons()) b.IsHitTestVisible = !busy;
        if (busy) foreach (var b in ItemButtons()) b.Opacity = 0.5; else foreach (var b in ItemButtons()) b.ClearValue(OpacityProperty);
        if (busy) FooterText.Text = what ?? Lang.T("S.Busy");
        else FooterText.SetResourceReference(TextBlock.TextProperty, FooterKey);
    }

    // ---- install ---------------------------------------------------------------

    private async void Install_Click(object sender, RoutedEventArgs e) => await InstallAsync();

    private bool Wanted(Component c) => c switch
    {
        Component.DotNet       => CbDotNet.IsChecked == true,
        Component.Vigem        => CbVigem.IsChecked == true,
        Component.Interception => CbInterception.IsChecked == true,
        _                      => CbApp.IsChecked == true,
    };

    private readonly record struct StepResult(bool Ok, bool Reboot);

    private async Task<int> InstallAsync()
    {
        var dir = ValidInstallDir(PathBox.Text);
        if (Wanted(Component.App))
        {
            if (dir is null) { Inform(Lang.T("S.Msg.BadPath"), warning: true); return 2; }
            if (!Directory.Exists(PayloadDir())) { Inform(Lang.T("S.Msg.PayloadMissing"), warning: true); return 2; }
            if (!await EnsurePemClosedAsync()) return 2;
        }

        SetBusy(true);
        bool rebootNeeded = false, appInstalled = false, failed = false;
        var notFinished = new List<string>();
        try
        {
            foreach (var c in Components.InstallOrder)
            {
                if (!Wanted(c) || (c != Component.App && IsInstalled(c, dir))) continue;
                var r = await InstallComponentAsync(c, dir);
                rebootNeeded |= r.Reboot;
                if (!r.Ok) notFinished.Add(Lang.T(Components.TitleKey(c)));
                else if (c == Component.App) appInstalled = true;
            }
        }
        catch (Exception ex)
        {
            failed = true;
            Log(Lang.F("S.Log.Error", ex.Message));
            Inform(Lang.F("S.Msg.Error", ex.Message), warning: true);
        }
        finally
        {
            SetBusy(false);
            if (!App.Quiet) await RescanAsync();
        }
        if (failed) return 1;
        if (notFinished.Count > 0)
        {
            Inform(Lang.F("S.Msg.ItemFailed", string.Join(", ", notFinished), LogFile), warning: true);
            return 1;
        }

        if (rebootNeeded)
            Inform(Lang.T("S.Msg.DoneReboot"));
        else if (appInstalled && dir is not null &&
                 Ask(Lang.T("S.Msg.LaunchNow"), Lang.T("S.Btn.OpenPem"), danger: false, quietAnswer: false))
        {
            try { Process.Start(new ProcessStartInfo(Path.Combine(dir, "PEM.exe")) { UseShellExecute = true, WorkingDirectory = dir }); }
            catch (Exception ex) { Log(Lang.F("S.Log.Error", ex.Message)); }
        }
        else if (!appInstalled)
            Inform(Lang.T("S.Msg.Done"));
        return rebootNeeded ? 3010 : 0;
    }

    // Installs one part. The caller handles the busy state and the result message.
    private async Task<StepResult> InstallComponentAsync(Component c, string? dir)
    {
        SetBusy(true, Lang.F("S.Busy.Item", Lang.T(Components.TitleKey(c))));
        switch (c)
        {
            case Component.DotNet:
                return new(await InstallDotNet() && DotNetInstalled(), false);
            case Component.Vigem:
                // Run with its own window: the bundled installer's silent switches are not verified.
                return new(await RunBundledInstaller(Maintenance.VigemExe, "", "ViGEmBus", showWindow: true), false);
            case Component.Interception:
            {
                bool ok = await RunBundledInstaller(Maintenance.DriverExe, "/install", "Interception", showWindow: false);
                return new(ok, ok);   // the driver loads only after Windows restarts
            }
            default:
            {
                var d = dir ?? throw new InvalidOperationException(Lang.T("S.Msg.BadPath"));
                await Task.Run(() => CopyApp(d));
                WriteRegistry(d);
                Maintenance.WriteUninstallEntry(d);
                Log(Lang.T("S.Log.Registered"));
                foreach (var name in GuideShortcutNames) RemoveShortcut(Environment.SpecialFolder.CommonPrograms, name);
                if (CbStartMenu.IsChecked == true)
                {
                    CreateAppShortcut(Environment.SpecialFolder.CommonPrograms, d);
                    CreateGuideShortcut(d);
                }
                else RemoveShortcut(Environment.SpecialFolder.CommonPrograms, ShortcutName);
                if (CbDesktop.IsChecked == true) CreateAppShortcut(Environment.SpecialFolder.CommonDesktopDirectory, d);
                try { Directory.CreateDirectory(MacroDir); Log(Lang.F("S.Log.MacroDir", MacroDir)); }
                catch (Exception ex) { Log(Lang.F("S.Log.Error", ex.Message)); }
                return new(true, false);
            }
        }
    }

    // ---- one part at a time ---------------------------------------------------

    private async void ItemInstall_Click(object sender, RoutedEventArgs e)
    {
        if (IsBusy) return;
        if (sender is FrameworkElement { Tag: string t } && Components.TryParse(t, out var c)) await InstallOneAsync(c);
    }

    private async void ItemRemove_Click(object sender, RoutedEventArgs e)
    {
        if (IsBusy || sender is not FrameworkElement { Tag: string t } || !Components.TryParse(t, out var c)) return;
        if (await RemoveOneAsync(c, confirm: true) is 0 or 3010 && c == Component.App && UninstallOnly &&
            Ask(Lang.T("S.Msg.AppRemovedClose"), Lang.T("S.Dlg.Close"), danger: false, quietAnswer: false))
            Close();
    }

    // /only=: installs or removes just the named parts, in a safe order.
    private async Task<int> RunOnlyAsync(IReadOnlyCollection<Component> only, bool confirm)
    {
        int code = 0;
        var dir = ValidInstallDir(PathBox.Text);
        IEnumerable<Component> order = App.UninstallMode ? Components.InstallOrder.Reverse() : Components.InstallOrder;
        foreach (var c in order.Where(only.Contains))
        {
            int one = App.UninstallMode ? await RemoveOneAsync(c, confirm)
                    : c != Component.App && IsInstalled(c, dir) ? 0
                    : await InstallOneAsync(c);
            code = Worse(code, one);
        }
        return code;
    }

    private async Task<int> InstallOneAsync(Component c)
    {
        var dir = ValidInstallDir(PathBox.Text);
        if (!CanInstall(c)) { Inform(Lang.T("S.Tip.ItemUnavailable"), warning: true); return 2; }
        if (c == Component.App)
        {
            if (dir is null) { Inform(Lang.T("S.Msg.BadPath"), warning: true); return 2; }
            if (!await EnsurePemClosedAsync()) return 2;
        }
        SetBusy(true);
        StepResult r;
        try { r = await InstallComponentAsync(c, dir); }
        catch (Exception ex) { Log(Lang.F("S.Log.Error", ex.Message)); r = new(false, false); }
        finally
        {
            SetBusy(false);
            if (!App.Quiet) await RescanAsync();
        }
        return Report(c, r);
    }

    private async Task<int> RemoveOneAsync(Component c, bool confirm)
    {
        var dir = UninstallDir();
        bool removeData = App.RemoveUserData;
        if (confirm && !App.Quiet)
        {
            var title = Lang.T("S.Title");
            var yes = Lang.T("S.Btn.ItemRemove");
            if (c == Component.App)
            {
                var (ok, wipe) = SetupDialog.ConfirmWithOption(this, Lang.F("S.Remove.App", dir), title, yes,
                                                               Lang.F("S.Uninst.RemoveData", UserDataDir, MacroDir), Lang.T("S.Tip.RemoveData"));
                if (!ok) return 2;
                removeData |= wipe;
            }
            else
            {
                var msg = Lang.T(c switch
                {
                    Component.DotNet => "S.Remove.DotNet",
                    Component.Vigem  => "S.Remove.Vigem",
                    _                => "S.Remove.Interception",
                });
                if (c == Component.Vigem && Ds4WindowsInstalled()) msg += "\n\n" + Lang.T("S.Remove.VigemDs4");
                if (!SetupDialog.Confirm(this, msg, title, yes, danger: true)) return 2;
            }
        }
        // The program and the runtime it runs on cannot be removed while P.E.M is open. A driver
        // can: P.E.M turns itself off first when it asks for this (quiet), so only ask in the window.
        if ((c is Component.App or Component.DotNet || !App.Quiet) && !await EnsurePemClosedAsync()) return 2;

        SetBusy(true);
        StepResult r;
        try { r = await RemoveComponentAsync(c, dir, removeData); }
        catch (Exception ex) { Log(Lang.F("S.Log.Error", ex.Message)); r = new(false, false); }
        finally
        {
            SetBusy(false);
            if (!App.Quiet) await RescanAsync();
        }
        return Report(c, r);
    }

    private int Report(Component c, StepResult r)
    {
        var name = Lang.T(Components.TitleKey(c));
        if (!r.Ok) { Inform(Lang.F("S.Msg.ItemFailed", name, LogFile), warning: true); return 1; }
        Inform(Lang.F(r.Reboot ? "S.Msg.ItemDoneReboot" : "S.Msg.ItemDone", name));
        return r.Reboot ? 3010 : 0;
    }

    // P.E.M must not be running while its files are replaced or removed.
    private async Task<bool> EnsurePemClosedAsync()
    {
        var running = Process.GetProcessesByName("PEM");
        if (running.Length == 0) return true;
        if (!Ask(Lang.T("S.Msg.PemRunning"), Lang.T("S.Btn.ClosePem"), danger: true, quietAnswer: true))
            return false;
        foreach (var p in running)
        {
            try { p.Kill(); await Task.Run(() => p.WaitForExit(5000)); Log(Lang.T("S.Log.Closed")); }
            catch (Exception ex) { Log(Lang.F("S.Log.Error", ex.Message)); }
            finally { p.Dispose(); }
        }
        if (Process.GetProcessesByName("PEM").Length == 0) return true;
        Inform(Lang.T("S.Msg.PemStillRunning"), warning: true);
        return false;
    }

    private static string PayloadDir() => Path.Combine(SetupDir, "payload");

    // True when winget reports success.
    private async Task<bool> InstallDotNet()
    {
        Log(Lang.T("S.Log.DotNetWinget"));
        Process? p;
        try
        {
            p = Process.Start(new ProcessStartInfo("winget",
                "install -e --id Microsoft.DotNet.DesktopRuntime.8 --accept-source-agreements --accept-package-agreements --silent")
                { UseShellExecute = false, CreateNoWindow = true });
        }
        catch { p = null; }
        if (p is null) { Log(Lang.T("S.Log.WingetMissing")); return false; }
        using (p)
        {
            await Task.Run(() => p.WaitForExit(600_000));
            int code = p.HasExited ? p.ExitCode : -1;
            Log(Lang.F("S.Log.Exit", ".NET 8", code));
            return code == 0;
        }
    }

    // Returns true when the installer reports success (0, or 3010 = success, restart required).
    private async Task<bool> RunBundledInstaller(string fileName, string args, string label, bool showWindow)
    {
        var exe = FindAsset(fileName);
        if (exe is null) { Log(Lang.F("S.Log.NotFound", label, fileName)); return false; }

        Log(Lang.F("S.Log.Running", label, Path.GetFileName(exe)));
        Process? p;
        try { p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = showWindow, CreateNoWindow = !showWindow }); }
        catch (Exception ex) { Log(Lang.F("S.Log.Error", ex.Message)); return false; }
        if (p is null) { Log(Lang.F("S.Log.StartFailed", label)); return false; }
        using (p)
        {
            await Task.Run(() => p.WaitForExit(600_000));
            int code = p.HasExited ? p.ExitCode : -1;
            Log(Lang.F("S.Log.Exit", label, code));
            return code == 0 || code == 3010;
        }
    }

    // Copies the payload, removes files a previous version installed that are gone now,
    // and records what was copied so uninstall removes exactly these files.
    private void CopyApp(string dir)
    {
        var payload = PayloadDir();
        Directory.CreateDirectory(dir);
        var previous = ReadManifest(dir);
        var copied = new List<string>();
        foreach (var src in Directory.EnumerateFiles(payload, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(payload, src);
            var dst = Path.Combine(dir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            File.Copy(src, dst, overwrite: true);
            copied.Add(rel);
        }
        // The installer itself, kept so Installed apps can open it to uninstall.
        var selfDst = Path.Combine(dir, Maintenance.FolderName, Maintenance.ExeName);
        if (Environment.ProcessPath is { } self && !string.Equals(Path.GetFullPath(self), selfDst, StringComparison.OrdinalIgnoreCase))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(selfDst)!);
            File.Copy(self, selfDst, overwrite: true);
            copied.Add(Path.Combine(Maintenance.FolderName, Maintenance.ExeName));
        }
        // The driver installers, so the kept copy (and P.E.M through it) can install or remove each driver.
        var assets = Path.Combine(SetupDir, "assets");
        if (Directory.Exists(assets))
            foreach (var src in Directory.EnumerateFiles(assets))
            {
                var rel = Path.Combine(Maintenance.FolderName, "assets", Path.GetFileName(src));
                var dst = Path.Combine(dir, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                if (!string.Equals(Path.GetFullPath(src), Path.GetFullPath(dst), StringComparison.OrdinalIgnoreCase))
                    File.Copy(src, dst, overwrite: true);
                copied.Add(rel);
            }
        foreach (var old in previous.Except(copied, StringComparer.OrdinalIgnoreCase))
            TryDelete(SafeChild(dir, old));
        File.WriteAllText(Path.Combine(dir, LangFileName), Lang.Current);
        copied.Add(LangFileName);
        File.WriteAllLines(Path.Combine(dir, ManifestName), copied);
        Dispatcher.Invoke(() => Log(Lang.F("S.Log.Copied", dir)));
    }

    private static List<string> ReadManifest(string dir)
    {
        try
        {
            var f = Path.Combine(dir, ManifestName);
            return File.Exists(f) ? File.ReadAllLines(f).Where(l => l.Trim().Length > 0).ToList() : new List<string>();
        }
        catch { return new List<string>(); }
    }

    // Resolves a manifest entry inside dir; null if it would point outside it.
    private static string? SafeChild(string dir, string rel)
    {
        var full = Path.GetFullPath(Path.Combine(dir, rel));
        return full.StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) ? full : null;
    }

    private static void TryDelete(string? file)
    {
        if (file is null) return;
        try { if (File.Exists(file)) File.Delete(file); } catch { }
    }

    private static void WriteRegistry(string dir)
    {
        using var k = Registry.LocalMachine.CreateSubKey(Lang.RegistryKey);
        k.SetValue("InstallDir", dir);
        k.SetValue("Language", Lang.Current);
        k.SetValue("Version", Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "");
    }

    private void CreateAppShortcut(Environment.SpecialFolder where, string dir)
    {
        var exe = Path.Combine(dir, "PEM.exe");
        CreateShortcut(Path.Combine(Environment.GetFolderPath(where), ShortcutName), exe, dir, exe + ",0", "P.E.M");
    }

    // Start menu link to the user guide in the language chosen in this installer.
    private void CreateGuideShortcut(string dir)
    {
        var guide = Path.Combine(dir, "Guide", GuideFile);
        if (!File.Exists(guide)) { Log(Lang.F("S.Log.NotFound", "Guide", guide)); return; }
        CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), GuideShortcutName),
                       guide, Path.GetDirectoryName(guide)!, Path.Combine(dir, "PEM.exe") + ",0", Lang.T("S.GuideShortcut"));
    }

    private void CreateShortcut(string lnkPath, string target, string workDir, string icon, string description)
    {
        object? shell = null, lnk = null;
        try
        {
            var t = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("WScript.Shell");
            shell = Activator.CreateInstance(t);
            dynamic sh = shell!;
            lnk = sh.CreateShortcut(lnkPath);
            dynamic l = lnk!;
            l.TargetPath = target;
            l.WorkingDirectory = workDir;
            l.IconLocation = icon;
            l.Description = description;
            l.Save();
            Log(Lang.F("S.Log.Shortcut", lnkPath));
        }
        catch (Exception ex) { Log(Lang.F("S.Log.ShortcutFailed", ex.Message)); }
        finally
        {
            if (lnk is not null && Marshal.IsComObject(lnk)) Marshal.FinalReleaseComObject(lnk);
            if (shell is not null && Marshal.IsComObject(shell)) Marshal.FinalReleaseComObject(shell);
        }
    }

    private static void RemoveShortcut(Environment.SpecialFolder where, string name) =>
        TryDelete(Path.Combine(Environment.GetFolderPath(where), name));

    // ---- uninstall -------------------------------------------------------------

    private async void Uninstall_Click(object sender, RoutedEventArgs e)
    {
        if (await UninstallAsync(confirm: true) is 0 or 3010 && UninstallOnly) Close();
    }

    private string UninstallDir() =>
        App.DirArg is { } d && ValidInstallDir(d) is { } vd ? vd
        : RegisteredInstallDir() ?? ValidInstallDir(PathBox.Text) ?? DefaultDir;

    private async Task<int> UninstallAsync(bool confirm)
    {
        var dir = UninstallDir();
        var keepDrivers = App.KeepDrivers;
        var removeData = App.RemoveUserData;
        var question = keepDrivers ? Lang.F("S.Msg.UninstallConfirmKeep", dir) : Lang.F("S.Msg.UninstallConfirm", dir);
        if (confirm && !App.Quiet)
        {
            var (ok, wipe) = SetupDialog.ConfirmWithOption(this, question, Lang.T("S.Title"), Lang.T("S.Btn.Uninstall"),
                                                           Lang.F("S.Uninst.RemoveData", UserDataDir, MacroDir), Lang.T("S.Tip.RemoveData"));
            if (!ok) return 2;
            removeData |= wipe;
        }
        if (!await EnsurePemClosedAsync()) return 2;

        SetBusy(true);
        bool rebootNeeded = false, failed = false;
        var notFinished = new List<string>();
        void Take(Component c, StepResult r)
        {
            rebootNeeded |= r.Reboot;
            if (!r.Ok) notFinished.Add(Lang.T(Components.TitleKey(c)));
        }
        try
        {
            Take(Component.App, await RemoveComponentAsync(Component.App, dir, removeData));
            if (keepDrivers)
                Log(Lang.T("S.Log.KeptDrivers"));
            else
            {
                if (InterceptionInstalled())
                    Take(Component.Interception, await RemoveComponentAsync(Component.Interception, dir, false));
                if (Ds4WindowsInstalled())
                    Log(Lang.T("S.Log.SkipVigem"));
                else if (VigemInstalled())
                    Take(Component.Vigem, await RemoveComponentAsync(Component.Vigem, dir, false));
            }
        }
        catch (Exception ex)
        {
            failed = true;
            Log(Lang.F("S.Log.Error", ex.Message));
            Inform(Lang.F("S.Msg.Error", ex.Message), warning: true);
        }
        finally
        {
            SetBusy(false);
            if (!App.Quiet) await RescanAsync();
        }
        if (failed) return 1;
        if (notFinished.Count > 0)
        {
            Inform(Lang.F("S.Msg.ItemFailed", string.Join(", ", notFinished), LogFile), warning: true);
            return 1;
        }
        Inform(Lang.T(keepDrivers ? "S.Msg.UninstallDoneKeep" : "S.Msg.UninstallDone"));
        return rebootNeeded ? 3010 : 0;
    }

    private const string DotNetDisplayName = @"^Microsoft Windows Desktop Runtime - 8\.\d+\.\d+ \(x64\)$";

    // Removes one part. The caller handles the busy state and the result message.
    private async Task<StepResult> RemoveComponentAsync(Component c, string dir, bool removeData)
    {
        SetBusy(true, Lang.F("S.Busy.Removing", Lang.T(Components.TitleKey(c))));
        switch (c)
        {
            case Component.App:
                await Task.Run(() => RemoveApp(dir));
                RemoveShortcut(Environment.SpecialFolder.CommonPrograms, ShortcutName);
                RemoveShortcut(Environment.SpecialFolder.CommonDesktopDirectory, ShortcutName);
                foreach (var name in GuideShortcutNames) RemoveShortcut(Environment.SpecialFolder.CommonPrograms, name);
                if (removeData) await Task.Run(RemoveUserData);
                else Log(Lang.T("S.Log.KeptUserData"));
                try { Registry.LocalMachine.DeleteSubKeyTree(Lang.RegistryKey, throwOnMissingSubKey: false); } catch { }
                Maintenance.DeleteUninstallEntry();
                if (UninstallOnly) Maintenance.PruneDir = dir;
                return new(true, false);
            case Component.Interception:
            {
                bool ok = await RunBundledInstaller(Maintenance.DriverExe, "/uninstall", "Interception", showWindow: false);
                return new(ok, ok);   // the driver stays loaded until Windows restarts
            }
            case Component.Vigem:
            {
                var r = await RunUninstallByDisplayName(@"^ViGEm\s*Bus\b", "ViGEmBus", hidden: null);
                if (r.Ran == 0) Log(Lang.F("S.Log.NoEntry", "ViGEmBus"));
                return new(r.Ran > 0 && r.Ok, r.Reboot);
            }
            default:
            {
                // The visible runtime installers first; then runtime packages left without one.
                var a = await RunUninstallByDisplayName(DotNetDisplayName, ".NET 8", hidden: false);
                var b = await RunUninstallByDisplayName(DotNetDisplayName, ".NET 8", hidden: true);
                if (a.Ran + b.Ran == 0) Log(Lang.F("S.Log.NoEntry", ".NET 8"));
                return new(a.Ran + b.Ran > 0 && a.Ok && b.Ok && !DotNetInstalled(), a.Reboot || b.Reboot);
            }
        }
    }

    // Removes only what this installer put there; a v0.1.1 install (no manifest) is
    // removed whole only when it is a folder named PEM that holds PEM.exe.
    private void RemoveApp(string dir)
    {
        if (!Directory.Exists(dir)) return;
        var manifest = ReadManifest(dir);
        if (manifest.Count > 0)
        {
            foreach (var rel in manifest) TryDelete(SafeChild(dir, rel));
            TryDelete(Path.Combine(dir, ManifestName));
            foreach (var sub in Directory.EnumerateDirectories(dir, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length))
                try { if (!Directory.EnumerateFileSystemEntries(sub).Any()) Directory.Delete(sub); } catch { }
            try { if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); } catch { }
        }
        else if (string.Equals(Path.GetFileName(dir.TrimEnd('\\')), "PEM", StringComparison.OrdinalIgnoreCase) &&
                 File.Exists(Path.Combine(dir, "PEM.exe")))
        {
            Directory.Delete(dir, recursive: true);
        }
        Dispatcher.Invoke(() => Log(Lang.F("S.Log.Removed", dir)));
    }

    // Settings, profiles, crash log (%LOCALAPPDATA%\PEM) and the default macro folder.
    // A macro folder the player chose elsewhere is theirs and is left alone.
    private void RemoveUserData()
    {
        foreach (var d in new[] { UserDataDir, MacroDir })
        {
            try
            {
                if (Directory.Exists(d)) Directory.Delete(d, recursive: true);
                Dispatcher.Invoke(() => Log(Lang.F("S.Log.Removed", d)));
            }
            catch (Exception ex) { Dispatcher.Invoke(() => Log(Lang.F("S.Log.Error", d + ": " + ex.Message))); }
        }
    }

    private readonly record struct UninstallRun(int Ran, bool Ok, bool Reboot);

    // Runs the uninstaller of every entry whose name matches. hidden: true = only entries
    // Installed apps does not show (SystemComponent = 1), false = only shown ones, null = both.
    private async Task<UninstallRun> RunUninstallByDisplayName(string regex, string label, bool? hidden)
    {
        int ran = 0;
        bool ok = true, reboot = false;
        foreach (var root in new[] {
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
            @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
        {
            using var key = Registry.LocalMachine.OpenSubKey(root);
            if (key is null) continue;
            foreach (var s in key.GetSubKeyNames())
            {
                using var sub = key.OpenSubKey(s);
                if (sub?.GetValue("DisplayName") is not string dn || !Regex.IsMatch(dn, regex)) continue;
                bool isHidden = sub.GetValue("SystemComponent") is int sc && sc == 1;
                if (hidden is { } h && h != isHidden) continue;
                var cmd = sub.GetValue("QuietUninstallString") as string ?? sub.GetValue("UninstallString") as string;
                if (string.IsNullOrEmpty(cmd)) continue;
                ran++;
                Log(Lang.F("S.Log.Running", label, dn));
                try
                {
                    // ViGEmBus and .NET packages register "MsiExec.exe /X{product code}": run it with a
                    // progress bar only. .NET installers register "<exe> /uninstall /quiet".
                    var msi = Regex.Match(cmd, @"msiexec(?:\.exe)?\s+/[xi]\s*(\{[0-9A-Fa-f-]{36}\})", RegexOptions.IgnoreCase);
                    if (!msi.Success && !cmd.Contains("/norestart", StringComparison.OrdinalIgnoreCase)) cmd += " /norestart";
                    var psi = msi.Success
                        ? new ProcessStartInfo("msiexec.exe", $"/x {msi.Groups[1].Value} /passive /norestart")
                        : new ProcessStartInfo("cmd.exe", "/c \"" + cmd + "\"");
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    using var p = Process.Start(psi);
                    if (p is null) { ok = false; continue; }
                    await Task.Run(() => p.WaitForExit(600_000));
                    int code = p.HasExited ? p.ExitCode : -1;
                    Log(Lang.F("S.Log.Exit", label, code));
                    // 3010 / 1641: done, restart needed. 1605: already gone.
                    if (code is 3010 or 1641) reboot = true;
                    else if (code is not (0 or 1605)) ok = false;
                }
                catch (Exception ex) { Log(Lang.F("S.Log.Error", ex.Message)); ok = false; }
            }
        }
        return new(ran, ok, reboot);
    }
}
