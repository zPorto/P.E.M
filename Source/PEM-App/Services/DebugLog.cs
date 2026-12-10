using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

namespace CodKbmBridge.Services;

// Debug mode log. Any thread may write; the Debug page drains it on the UI thread.
// When Enabled is false, Write costs one volatile read.
public static class DebugLog
{
    private const int MaxPending = 20_000;
    private static readonly ConcurrentQueue<string> Pending = new();
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static volatile bool _enabled;
    private static int _dropped;

    public static bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value) return;
            _enabled = value;
            Add("app", value ? "debug mode on" : "debug mode off");
        }
    }

    public static void Write(string category, string message)
    {
        if (!_enabled) return;
        Add(category, message);
    }

    private static void Add(string category, string message)
    {
        if (Pending.Count >= MaxPending) { System.Threading.Interlocked.Increment(ref _dropped); return; }
        var t = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
        Pending.Enqueue($"{t}  {category,-7} {message}");
    }

    // UI thread: takes everything written since the last call.
    public static List<string> Drain()
    {
        var lines = new List<string>();
        while (lines.Count < 5000 && Pending.TryDequeue(out var s)) lines.Add(s);
        int dropped = System.Threading.Interlocked.Exchange(ref _dropped, 0);
        if (dropped > 0) lines.Add($"... {dropped} lines dropped (log was not being read fast enough)");
        return lines;
    }

    public static double Seconds => Clock.Elapsed.TotalSeconds;
}
