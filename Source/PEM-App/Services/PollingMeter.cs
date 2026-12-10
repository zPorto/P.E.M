using System;

namespace CodKbmBridge.Services;

// Estimates a mouse's report rate from the time between its movement reports.
// Gaps over 20 ms are pauses (the mouse stopped), not reports, and are ignored.
// Only the input thread calls Report; any thread may read Hz.
public sealed class PollingMeter
{
    private static readonly int[] Standard = { 125, 250, 500, 1000, 2000, 4000, 8000 };
    private const int Samples = 128;
    private readonly double[] _intervals = new double[Samples];
    private int _count, _next;
    private double _last = double.NaN;
    private volatile int _hz;

    public int Hz => _hz;

    public void Report(double nowSeconds)
    {
        double gap = nowSeconds - _last;
        _last = nowSeconds;
        if (!(gap > 0) || gap > 0.020) return;
        _intervals[_next] = gap;
        _next = (_next + 1) % Samples;
        if (_count < Samples) _count++;
        if (_count >= 32 && _next % 16 == 0) _hz = Estimate(_intervals.AsSpan(0, _count));
    }

    public void Reset()
    {
        _count = _next = 0;
        _last = double.NaN;
        _hz = 0;
    }

    // 30th-percentile interval -> rate, snapped to the nearest standard rate when within 20 %.
    // Not the median: a slowly moving mouse skips reports, which only makes gaps longer.
    public static int Estimate(ReadOnlySpan<double> intervals)
    {
        if (intervals.Length == 0) return 0;
        var copy = intervals.ToArray();
        Array.Sort(copy);
        double typical = copy[copy.Length * 3 / 10];
        if (!(typical > 0)) return 0;
        double hz = 1.0 / typical;
        foreach (var s in Standard)
            if (Math.Abs(hz - s) <= s * 0.2) return s;
        return (int)Math.Round(hz);
    }
}
