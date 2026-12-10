using System.Collections.Generic;

namespace CodKbmBridge.Mapping;

// "Smoothing off": mouse counts of the last few milliseconds turned into the same
// scale the smoothing accumulator uses (counts / ReferenceDecayHz), so the right
// stick shows only current mouse speed and drops to zero as soon as the window empties.
public sealed class VelocityWindow
{
    private readonly Queue<(double T, int Dx, int Dy)> _samples = new();
    private long _sumX, _sumY;

    public void Add(double nowSeconds, int dx, int dy)
    {
        _samples.Enqueue((nowSeconds, dx, dy));
        _sumX += dx;
        _sumY += dy;
        // Bound memory: an 8 kHz mouse fills a 32 ms window with ~256 samples.
        while (_samples.Count > 4096) Drop();
    }

    // Accumulator-equivalent value at time now for a window of length window seconds.
    public (double X, double Y) Read(double nowSeconds, double windowSeconds)
    {
        while (_samples.Count > 0 && nowSeconds - _samples.Peek().T > windowSeconds) Drop();
        if (_samples.Count == 0 || windowSeconds <= 0) return (0, 0);
        double k = 1.0 / (windowSeconds * AimMath.ReferenceDecayHz);
        return (_sumX * k, _sumY * k);
    }

    public void Clear()
    {
        _samples.Clear();
        _sumX = _sumY = 0;
    }

    private void Drop()
    {
        var s = _samples.Dequeue();
        _sumX -= s.Dx;
        _sumY -= s.Dy;
    }
}
