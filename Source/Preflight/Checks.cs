using System;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using Microsoft.Win32;

namespace CodKbmBridge.Preflight;

public enum State { Ok, Warn, Missing, VersionMismatch, Detected, RebootRequired, Blocked, Unknown }

public sealed record CheckResult(string Title, State State, string? Detail, string? FixUrl);

public interface ICheck { CheckResult Run(); }

internal sealed class AdminCheck : ICheck
{
    public CheckResult Run()
    {
        using var id = System.Security.Principal.WindowsIdentity.GetCurrent();
        var p = new System.Security.Principal.WindowsPrincipal(id);
        bool admin = p.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        return admin
            ? new("Administrator rights", State.Ok, "Running elevated", null)
            : new("Administrator rights", State.Blocked, "Preflight must run as administrator", null);
    }
}

internal sealed class DotNetCheck : ICheck
{
    public CheckResult Run()
    {
        var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("dotnet", "--list-runtimes")
        { RedirectStandardOutput = true, UseShellExecute = false });
        if (p is null) return new(".NET 8 Desktop Runtime", State.Missing,
            "dotnet.exe not found on PATH", "https://dotnet.microsoft.com/download/dotnet/8.0");
        p.WaitForExit(5000);
        string output = p.StandardOutput.ReadToEnd();
        bool has8 = output.Split('\n').Any(l => l.Contains("Microsoft.WindowsDesktop.App 8."));
        return has8
            ? new(".NET 8 Desktop Runtime", State.Ok, "Installed", null)
            : new(".NET 8 Desktop Runtime", State.Missing, "Not installed",
                "https://dotnet.microsoft.com/download/dotnet/8.0");
    }
}

internal sealed class DiskSpaceCheck : ICheck
{
    private readonly string _drive;
    private readonly long _minBytes;
    public DiskSpaceCheck(string drive, long minBytes) { _drive = drive; _minBytes = minBytes; }
    public CheckResult Run()
    {
        var di = new DriveInfo(_drive);
        bool ok = di.AvailableFreeSpace >= _minBytes;
        string det = $"{di.AvailableFreeSpace / (1024 * 1024)} MiB free on {_drive}";
        return ok ? new("Free disk space", State.Ok, det, null)
                  : new("Free disk space", State.Missing, det + $" (need {_minBytes / (1024 * 1024)} MiB)", null);
    }
}

internal sealed class TpmCheck : ICheck
{
    public CheckResult Run()
    {
        try
        {
            // ManagementScope does NOT implement IDisposable, so we cannot "using" it.
            var scope = new ManagementScope(@"\\.\ROOT\CIMV2\Security\MicrosoftTpm");
            scope.Connect();
            using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM Win32_Tpm"));
            using var col = searcher.Get();
            foreach (ManagementObject tpm in col)
            {
                string? ver = tpm["SpecVersion"] as string;
                bool enabled = tpm["IsEnabled_InitialValue"] is bool b && b;
                if (ver is not null && ver.Contains("2.0"))
                    return new("TPM 2.0", enabled ? State.Ok : State.Warn,
                        enabled ? $"Present and enabled ({ver})" : $"Present but disabled ({ver})", null);
                return new("TPM 2.0", State.Warn, $"Present but not 2.0 ({ver})", null);
            }
            return new("TPM 2.0", State.Warn, "No TPM device reported", null);
        }
        catch (Exception ex)
        {
            return new("TPM 2.0", State.Unknown, "Cannot query TPM: " + ex.Message, null);
        }
    }
}

internal sealed class SecureBootCheck : ICheck
{
    [DllImport("kernel32.dll")] private static extern bool IsNativeVhdBoot(out bool v);

    public CheckResult Run()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State");
            if (key is null)
                return new("Secure Boot", State.Warn, "Status key not present (BIOS/legacy boot?)", null);
            object? v = key.GetValue("UEFISecureBootEnabled");
            bool on = v is int iv && iv == 1;
            return new("Secure Boot", on ? State.Ok : State.Warn,
                on ? "Enabled" : "Disabled (not required by this app)", null);
        }
        catch (Exception ex)
        {
            return new("Secure Boot", State.Unknown, ex.Message, null);
        }
    }
}

internal sealed class HvciCheck : ICheck
{
    public CheckResult Run()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity");
            if (key is null) return new("HVCI / Core Isolation", State.Ok, "Not configured", null);
            object? v = key.GetValue("Enabled");
            bool on = v is int iv && iv == 1;
            return on
                ? new("HVCI / Core Isolation", State.Warn,
                    "HVCI is ENABLED. The Interception driver may fail to load. If it does, turn off Core Isolation / Memory Integrity in Windows Security and reboot.", null)
                : new("HVCI / Core Isolation", State.Ok, "Disabled", null);
        }
        catch (Exception ex)
        {
            return new("HVCI / Core Isolation", State.Unknown, ex.Message, null);
        }
    }
}

internal sealed class InterceptionCheck : ICheck
{
    public CheckResult Run()
    {
        bool driverPresent =
            File.Exists(@"C:\Windows\System32\drivers\keyboard.sys.bak") ||  // oblita backup created by installer
            ServiceExists("keyboard") && ServiceExists("mouse");             // fuzzy; some builds vary
        bool keybdSvc = ServiceExists("keyboard");
        bool mouseSvc = ServiceExists("mouse");

        if (keybdSvc && mouseSvc)
            return new("Interception driver", State.Ok, "Services 'keyboard' and 'mouse' present", null);
        return new("Interception driver", State.Missing,
            "Install it with PEMSetup.exe (or run 'Driver.exe /install' as administrator). Reboot required.",
            "http://www.oblita.com/interception");
    }

    private static bool ServiceExists(string name)
    {
        try
        {
            using var sc = new ServiceController(name);
            _ = sc.Status;
            return true;
        }
        catch { return false; }
    }
}

internal sealed class ViGEmBusCheck : ICheck
{
    public CheckResult Run()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Services\ViGEmBus");
            if (key is null)
                return new("ViGEmBus 1.22.0", State.Missing,
                    "Not installed. Download the signed 1.22.0 setup from the official GitHub release.",
                    "https://github.com/nefarius/ViGEmBus/releases");
            return new("ViGEmBus 1.22.0", State.Ok, "Driver service present", null);
        }
        catch (Exception ex)
        {
            return new("ViGEmBus 1.22.0", State.Unknown, ex.Message, null);
        }
    }
}

internal sealed class Ds4WindowsCheck : ICheck
{
    public CheckResult Run()
    {
        bool found = IsInstalled("DS4Windows") || DirExists(@"C:\Program Files\DS4Windows")
                     || DirExists(@"C:\Program Files (x86)\DS4Windows");
        return found
            ? new("DS4Windows", State.Detected,
                "DS4Windows detected. Uninstall will NOT remove ViGEmBus (shared dependency).", null)
            : new("DS4Windows", State.Ok, "Not installed", null);
    }

    private static bool DirExists(string p) { try { return Directory.Exists(p); } catch { return false; } }

    private static bool IsInstalled(string name)
    {
        foreach (var root in new[] {
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
            @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
        {
            using var key = Registry.LocalMachine.OpenSubKey(root);
            if (key is null) continue;
            foreach (var s in key.GetSubKeyNames())
            {
                using var sub = key.OpenSubKey(s);
                var dn = sub?.GetValue("DisplayName") as string;
                if (dn is not null && dn.Contains(name, StringComparison.OrdinalIgnoreCase)) return true;
            }
        }
        return false;
    }
}

internal sealed class RebootPendingCheck : ICheck
{
    public CheckResult Run()
    {
        bool pending =
            Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending") is not null
         || Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired") is not null;
        return pending
            ? new("Pending reboot", State.RebootRequired, "Windows is waiting to reboot. Interception install needs a clean boot.", null)
            : new("Pending reboot", State.Ok, "None", null);
    }
}
