using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace CodKbmBridge.Models;

public sealed class CurvePoint
{
    public double X { get; set; }
    public double Y { get; set; }
    public CurvePoint() { }
    public CurvePoint(double x, double y) { X = x; Y = y; }
}

// Piecewise-linear response curve on [0..1] x [0..1]: input aim speed -> stick push.
// The editor changes Points on the UI thread; the output thread samples an
// immutable snapshot that Commit() publishes.
public sealed class Curve
{
    public List<CurvePoint> Points { get; set; } = DefaultPoints();

    // X and Y arrays are published together so a reader never pairs arrays of different lengths.
    private sealed record Table(double[] Xs, double[] Ys);
    private volatile Table _table = new(Array.Empty<double>(), Array.Empty<double>());

    public static List<CurvePoint> DefaultPoints() => new()
    {
        new(0.00, 0.00),
        new(0.25, 0.15),
        new(0.50, 0.40),
        new(0.75, 0.72),
        new(1.00, 1.00),
    };

    // v0.1.1 saved tuple points as "{}", which load as (0,0). A usable curve has
    // at least two points, starts at x=0, ends at x=1 and is not flat zero.
    [JsonIgnore]
    public bool IsValid =>
        Points is { Count: >= 2 } &&
        Points.All(p => double.IsFinite(p.X) && double.IsFinite(p.Y)) &&
        Math.Abs(Points.Min(p => p.X)) < 1e-6 &&
        Math.Abs(Points.Max(p => p.X) - 1) < 1e-6 &&
        Points.Max(p => p.Y) > 0;

    public void ResetToDefault()
    {
        Points = DefaultPoints();
        Commit();
    }

    public static List<CurvePoint> LinearPoints() => new() { new(0, 0), new(1, 1) };

    // y = x^exponent. 1 = straight line; above 1 = slow small movements and fast big ones;
    // below 1 = the opposite. Sampled every 1/16, plus points spaced by a factor of √2 below
    // 1/16: the lines between points follow the true curve within about 1 % down to the
    // smallest mouse movement P.E.M sends (a curve below 1 is steepest right at zero).
    public static List<CurvePoint> ExponentialPoints(double exponent)
    {
        double e = double.IsFinite(exponent) ? Math.Clamp(exponent, 0.2, 5) : 2;
        var xs = new List<double> { 0 };
        for (double x = FinestX; x < 1 / 16.0 - 1e-9; x *= Math.Sqrt(2)) xs.Add(x);
        for (int i = 1; i <= 16; i++) xs.Add(i / 16.0);
        return xs.Select(x => new CurvePoint(Math.Round(x, 6), Math.Round(Math.Pow(x, e), 6))).ToList();
    }

    // Smallest stick input P.E.M produces at sensitivity 0.5 is about 0.0018; the
    // dense part of a curve starts just below it.
    private const double FinestX = 0.0015;

    // Square root (y = √x) with points spaced by a factor of √2 from FinestX to 1.
    // Cancels a game whose turn speed grows with the square of the stick push
    // (measured in Modern Warfare 4 with its "Linear" curve, December 2026), so the
    // turn speed grows in a straight line with mouse speed.
    public static List<CurvePoint> SquareRootPoints()
    {
        var pts = new List<CurvePoint> { new(0, 0) };
        for (double x = FinestX; x < 0.999; x *= Math.Sqrt(2))
            pts.Add(new CurvePoint(Math.Round(x, 6), Math.Round(Math.Sqrt(x), 6)));
        pts.Add(new CurvePoint(1, 1));
        return pts;
    }

    public static List<CurvePoint> Copy(IEnumerable<CurvePoint> points) =>
        points.Select(p => new CurvePoint(p.X, p.Y)).ToList();

    public void SetPoints(List<CurvePoint> points)
    {
        Points = points;
        Commit();
    }

    public void SortAndClamp()
    {
        foreach (var p in Points)
        {
            p.X = Math.Clamp(p.X, 0, 1);
            p.Y = Math.Clamp(p.Y, 0, 1);
        }
        Points.Sort((a, b) => a.X.CompareTo(b.X));
    }

    public void Commit()
    {
        if (!IsValid) Points = DefaultPoints();
        SortAndClamp();
        _table = new Table(Points.Select(p => p.X).ToArray(), Points.Select(p => p.Y).ToArray());
    }

    // x in [0..1] (magnitude). Returns [0..1].
    public double Sample(double x)
    {
        var t0 = _table;
        if (t0.Xs.Length < 2) { Commit(); t0 = _table; }
        var xs = t0.Xs; var ys = t0.Ys;
        if (x <= 0) return 0;
        if (x >= 1) return ys[^1];
        for (int i = 0; i < xs.Length - 1; i++)
        {
            if (x >= xs[i] && x <= xs[i + 1])
            {
                double t = (x - xs[i]) / Math.Max(1e-9, xs[i + 1] - xs[i]);
                return ys[i] + t * (ys[i + 1] - ys[i]);
            }
        }
        return ys[^1];
    }
}
