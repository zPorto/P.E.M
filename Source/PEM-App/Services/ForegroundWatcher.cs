using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace CodKbmBridge.Services;

// Polls the foreground window and emits exe-name changes.
// Light-touch design: no SetWinEventHook, just a 500 ms poll on a background thread.
public sealed class ForegroundWatcher : IDisposable
{
    public event Action<string>? ForegroundChanged;

    private readonly Thread _t;
    private volatile bool _run;
    private string _last = "";

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint   GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageNameW(IntPtr h, uint flags, StringBuilder buf, ref uint sz);

    public ForegroundWatcher()
    {
        _run = true;
        _t = new Thread(Loop) { IsBackground = true, Name = "ForegroundWatcher" };
        _t.Start();
    }

    private void Loop()
    {
        while (_run)
        {
            try
            {
                var exe = GetForegroundExe();
                if (!string.IsNullOrEmpty(exe) && !string.Equals(exe, _last, StringComparison.OrdinalIgnoreCase))
                {
                    _last = exe;
                    ForegroundChanged?.Invoke(exe);
                }
            }
            catch { /* swallow — polling must survive */ }
            Thread.Sleep(500);
        }
    }

    private static string GetForegroundExe()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return "";
        GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0) return "";
        var h = OpenProcess(0x1000, false, pid);
        if (h == IntPtr.Zero) return "";
        try
        {
            var sb = new StringBuilder(1024);
            uint sz = (uint)sb.Capacity;
            if (!QueryFullProcessImageNameW(h, 0, sb, ref sz)) return "";
            var full = sb.ToString();
            int sl = full.LastIndexOfAny(new[] { '\\', '/' });
            return sl >= 0 ? full[(sl + 1)..] : full;
        }
        finally { CloseHandle(h); }
    }

    public void Dispose()
    {
        _run = false;
        try { _t.Join(200); } catch { }
    }
}
