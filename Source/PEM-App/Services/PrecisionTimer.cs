using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace CodKbmBridge.Services;

// Sub-millisecond sleeps for the 1 kHz output loop without spinning a CPU core.
// Uses a high-resolution waitable timer (Windows 10 1803+); falls back to
// timeBeginPeriod(1) + Sleep(1) when that flag is not supported.
internal sealed class PrecisionTimer : IDisposable
{
    private const uint CREATE_WAITABLE_TIMER_HIGH_RESOLUTION = 0x00000002;
    private const uint TIMER_ALL_ACCESS = 0x1F0003;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWaitableTimerExW(IntPtr attrs, string? name, uint flags, uint access);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetWaitableTimer(IntPtr h, ref long due, int period, IntPtr cb, IntPtr arg, bool resume);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr h);
    [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint ms);

    private IntPtr _timer;
    private readonly bool _periodRaised;

    public PrecisionTimer()
    {
        _timer = CreateWaitableTimerExW(IntPtr.Zero, null, CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, TIMER_ALL_ACCESS);
        if (_timer == IntPtr.Zero)
            _periodRaised = timeBeginPeriod(1) == 0;
    }

    public void Sleep(double seconds)
    {
        if (seconds <= 0) return;
        if (_timer != IntPtr.Zero)
        {
            long due = -(long)(seconds * 10_000_000);   // relative, 100 ns units
            if (due == 0) due = -1;
            if (SetWaitableTimer(_timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
            {
                WaitForSingleObject(_timer, 1000);
                return;
            }
        }
        Thread.Sleep(Math.Max(1, (int)(seconds * 1000)));
    }

    public void Dispose()
    {
        if (_timer != IntPtr.Zero) { CloseHandle(_timer); _timer = IntPtr.Zero; }
        if (_periodRaised) timeEndPeriod(1);
    }
}
