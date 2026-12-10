using System;
using System.Threading;

namespace CodKbmBridge.Services;

// One P.E.M per PC. A second launch signals the first one to show its window.
internal static class SingleInstance
{
    private const string MutexName = @"Global\PEM.App.SingleInstance";
    private const string ShowEventName = @"Global\PEM.App.ShowWindow";

    private static Mutex? _mutex;
    private static EventWaitHandle? _show;

    public static bool TryAcquire()
    {
        try
        {
            _mutex = new Mutex(true, MutexName, out bool created);
            if (!created) { _mutex.Dispose(); _mutex = null; return false; }
        }
        catch (UnauthorizedAccessException)
        {
            return false;     // exists, owned by another (elevated) instance
        }

        _show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        var t = new Thread(() =>
        {
            while (_show.WaitOne())
                App.UiInvoke(App.ShowMain);
        }) { IsBackground = true, Name = "SingleInstance" };
        t.Start();
        return true;
    }

    public static void SignalExisting()
    {
        try
        {
            using var ev = EventWaitHandle.OpenExisting(ShowEventName);
            ev.Set();
        }
        catch { }
    }
}
