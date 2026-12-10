using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using CodKbmBridge.Interception;
using Microsoft.Win32;

namespace CodKbmBridge.Services;

public enum ReqState
{
    Ok,              // installed and working
    Missing,         // not installed
    RestartNeeded,   // installed, but Windows has not loaded it (or it does not answer)
    RemovalPending,  // removed, still loaded until Windows restarts (still works)
    Broken,          // present but cannot be loaded
}

public sealed record ReqReport(ReqState Vigem, ReqState Interception, ReqState Dll)
{
    public static bool Works(ReqState s) => s is ReqState.Ok or ReqState.RemovalPending;
    public bool Ready => Works(Vigem) && Works(Interception) && Dll == ReqState.Ok;
}

// What P.E.M needs to turn on: the ViGEmBus driver, the Interception driver and
// interception.dll next to PEM.exe. Registry entries say what is installed; opening the
// driver says whether Windows has it loaded.
public static class Requirements
{
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadLibraryW(string name);

    // Installed + working -> state. Pure, so the combinations can be checked on their own.
    public static ReqState Combine(bool registered, bool working) => (registered, working) switch
    {
        (true, true)   => ReqState.Ok,
        (true, false)  => ReqState.RestartNeeded,
        (false, true)  => ReqState.RemovalPending,
        _              => ReqState.Missing,
    };

    // bridgeActive: P.E.M is on, so both drivers are evidently loaded and are not probed again.
    public static ReqReport Check(bool bridgeActive)
    {
        var dll = CheckDll();
        bool vigemWorks = bridgeActive || ProbeVigem();
        // Without a loadable interception.dll the driver cannot be opened: trust the registry.
        bool interRegistered = InterceptionRegistered();
        bool interWorks = bridgeActive || (dll == ReqState.Ok ? ProbeInterception() : interRegistered);
        return new ReqReport(Combine(VigemRegistered(), vigemWorks), Combine(interRegistered, interWorks), dll);
    }

    public static Task<ReqReport> CheckAsync(bool bridgeActive) => Task.Run(() => Check(bridgeActive));

    private static bool VigemRegistered() => KeyExists(@"SYSTEM\CurrentControlSet\Services\ViGEmBus");

    // Interception registers its filter drivers as the "keyboard" and "mouse" services
    // (Windows' own are kbdclass and mouclass).
    private static bool InterceptionRegistered() =>
        KeyExists(@"SYSTEM\CurrentControlSet\Services\keyboard") || KeyExists(@"SYSTEM\CurrentControlSet\Services\mouse");

    private static bool KeyExists(string path)
    {
        try { using var k = Registry.LocalMachine.OpenSubKey(path); return k is not null; }
        catch { return false; }
    }

    private static ReqState CheckDll()
    {
        var dll = Path.Combine(AppContext.BaseDirectory, "interception.dll");
        if (!File.Exists(dll)) return ReqState.Missing;
        return LoadLibraryW(dll) != IntPtr.Zero ? ReqState.Ok : ReqState.Broken;
    }

    private static bool ProbeVigem()
    {
        try
        {
            using var _ = new Nefarius.ViGEm.Client.ViGEmClient();
            return true;
        }
        catch (Exception ex)
        {
            DebugLog.Write("req", "ViGEmBus did not answer: " + ex.Message);
            return false;
        }
    }

    // Opens and closes an Interception context: it fails when the driver is not loaded.
    private static bool ProbeInterception()
    {
        try
        {
            var ctx = InterceptionNative.interception_create_context();
            if (ctx == IntPtr.Zero) return false;
            InterceptionNative.interception_destroy_context(ctx);
            return true;
        }
        catch (Exception ex)
        {
            DebugLog.Write("req", "Interception did not answer: " + ex.Message);
            return false;
        }
    }
}

// The installer copy kept with an installed P.E.M (<install>\Uninstall\PEMSetup.exe).
// It installs or removes one part with /only=; P.E.M runs as administrator, so it starts
// without another prompt.
public static class SetupRunner
{
    public static string Path => System.IO.Path.Combine(AppContext.BaseDirectory, "Uninstall", "PEMSetup.exe");
    public static bool Available => File.Exists(Path);

    // Exit codes: 0 done, 3010 done + restart, 1 failed, 2 nothing done, 3 installer already open.
    public static Task<int> RunPartAsync(bool install, string part, string lang) => Task.Run(() =>
    {
        var psi = new ProcessStartInfo(Path) { UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory };
        psi.ArgumentList.Add(install ? "/install" : "/uninstall");
        psi.ArgumentList.Add("/only=" + part);
        psi.ArgumentList.Add("/quiet");
        psi.ArgumentList.Add("/lang=" + lang);
        DebugLog.Write("req", $"running installer: {string.Join(' ', psi.ArgumentList)}");
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("PEMSetup.exe did not start.");
        p.WaitForExit();
        DebugLog.Write("req", $"installer exit code {p.ExitCode}");
        return p.ExitCode;
    });

    // The installer window, where every part (and P.E.M itself) can be removed.
    public static void OpenWindow() =>
        Process.Start(new ProcessStartInfo(Path) { UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory })?.Dispose();
}
