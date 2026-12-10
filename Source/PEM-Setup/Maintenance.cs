using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Win32;

namespace PEMSetup;

// The installed copy of the installer (<install>\Uninstall\PEMSetup.exe) and the
// Windows "Installed apps" entry that points at it.
public static class Maintenance
{
    public const string FolderName = "Uninstall";
    public const string ExeName = "PEMSetup.exe";
    public const string DriverExe = "Driver.exe";
    public const string VigemExe = "ViGEmBus_1.22.0_x64_x86_arm64.exe";
    public const string ManifestName = "install.list";
    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PEM";
    private const string TempPrefix = "PEM-Setup-";

    public static string SetupDir { get; } =
        Path.GetDirectoryName(Environment.ProcessPath ?? AppContext.BaseDirectory) ?? AppContext.BaseDirectory;

    // Set after an uninstall run from a temporary copy: the install folder whose
    // leftovers (the locked installed copy) are removed once every copy has exited.
    public static string? PruneDir { get; set; }

    public static bool RunningFromInstalledCopy() =>
        string.Equals(Path.GetFileName(SetupDir.TrimEnd('\\')), FolderName, StringComparison.OrdinalIgnoreCase) &&
        File.Exists(Path.Combine(Path.GetDirectoryName(SetupDir.TrimEnd('\\'))!, ManifestName));

    // Copies the installer to %TEMP%, runs it there with the same arguments, waits, and
    // returns its exit code (so a quiet uninstall still reports its result).
    public static int RelaunchFromTemp(string[] args)
    {
        try
        {
            var temp = Path.Combine(Path.GetTempPath(), TempPrefix + Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(Path.Combine(temp, "assets"));
            var exe = Path.Combine(temp, ExeName);
            File.Copy(Environment.ProcessPath!, exe);
            // The bundled driver installers, so the temporary copy can install or remove each part.
            var assets = Path.Combine(SetupDir, "assets");
            if (Directory.Exists(assets))
                foreach (var f in Directory.EnumerateFiles(assets))
                    File.Copy(f, Path.Combine(temp, "assets", Path.GetFileName(f)));

            var psi = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = temp };
            foreach (var a in args.Where(a => !a.StartsWith("/cleanup=", StringComparison.OrdinalIgnoreCase)))
                psi.ArgumentList.Add(a);
            if (!args.Any(a => a.StartsWith("/dir=", StringComparison.OrdinalIgnoreCase)))
                psi.ArgumentList.Add("/dir=" + Path.GetDirectoryName(SetupDir.TrimEnd('\\')));
            psi.ArgumentList.Add("/cleanup=" + temp);
            using var p = Process.Start(psi);
            if (p is null) return 1;
            p.WaitForExit();
            return p.ExitCode;
        }
        catch { return 1; }
    }

    // After this process exits: delete the temporary copy and, after an uninstall, what the
    // installed copy left behind. A short delay lets the waiting parent copy exit first.
    public static void ScheduleCleanup()
    {
        var temp = App.CleanupDir;
        if (temp is null) return;
        var full = Path.GetFullPath(temp).TrimEnd('\\');
        var tempRoot = Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\');
        if (!string.Equals(Path.GetDirectoryName(full), tempRoot, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(full).StartsWith(TempPrefix, StringComparison.Ordinal)) return;

        // Retry for up to 30 s: the copies stay locked briefly after their processes exit
        // (the waiting parent, and scanners that open a freshly closed executable).
        static string RetryDelete(string test, string action) =>
            $"for /l %i in (1,1,30) do @if exist \"{test}\" (ping -n 2 127.0.0.1 >nul & {action} 2>nul)";
        var cmd = "ping -n 2 127.0.0.1 >nul";
        if (PruneDir is { } dir)
        {
            var u = Path.Combine(dir, FolderName);
            var exe = Path.Combine(u, ExeName);
            var assets = Path.Combine(u, "assets");
            cmd += " & " + RetryDelete(exe, $"del /f /q \"{exe}\"") +
                   $" & del /f /q \"{assets}\\*\" 2>nul & rd \"{assets}\" 2>nul & rd \"{u}\" 2>nul & rd \"{dir}\" 2>nul";
        }
        cmd += " & " + RetryDelete(full, $"rd /s /q \"{full}\"");
        try
        {
            Process.Start(new ProcessStartInfo("cmd.exe", "/c " + cmd)
            { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = tempRoot })?.Dispose();
        }
        catch { }
    }

    public static string DisplayVersion() =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";

    // Makes P.E.M show up in Settings > Apps > Installed apps and in Control Panel >
    // Programs and Features. Uninstall there opens this installer's window.
    public static void WriteUninstallEntry(string dir)
    {
        var exe = Path.Combine(dir, FolderName, ExeName);
        long bytes = 0;
        try { bytes = new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length); } catch { }
        using var k = Registry.LocalMachine.CreateSubKey(UninstallKey);
        k.SetValue("DisplayName", "P.E.M");
        k.SetValue("DisplayVersion", DisplayVersion());
        k.SetValue("Publisher", "P.E.M");
        k.SetValue("DisplayIcon", Path.Combine(dir, "PEM.exe") + ",0");
        k.SetValue("InstallLocation", dir);
        k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
        k.SetValue("EstimatedSize", (int)Math.Min(int.MaxValue, bytes / 1024), RegistryValueKind.DWord);
        k.SetValue("UninstallString", $"\"{exe}\" /uninstall");
        k.SetValue("QuietUninstallString", $"\"{exe}\" /uninstall /quiet");
        k.SetValue("NoModify", 1, RegistryValueKind.DWord);
        k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    public static void DeleteUninstallEntry()
    {
        try { Registry.LocalMachine.DeleteSubKeyTree(UninstallKey, throwOnMissingSubKey: false); } catch { }
    }
}
