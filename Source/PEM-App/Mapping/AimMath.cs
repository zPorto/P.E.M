using System;
using CodKbmBridge.Models;

namespace CodKbmBridge.Mapping;

// Mouse movement -> right stick. Pure functions so they can be checked without drivers.
// Mouse: +dx = right, +dy = down (Windows raw input). Stick: +x = right, +y = up,
// both in [-1, 1].
public static class AimMath
{
    // Stick push per mouse count at sensitivity 1.0.
    public const double SensitivityUnit = 0.001;

    public static (double X, double Y) MouseToStick(double accX, double accY, Profile p) =>
        MouseToStick(accX, accY, p.SensitivityX, p.SensitivityY, p.InvertLookX, p.InvertLookY,
                     p.UseCustomCurve ? p.LookCurve : null, p.DeadzoneMin, p.DeadzoneMax, p.DeadzoneShape);

    public static (double X, double Y) MouseToStick(
        double accX, double accY, double sensX, double sensY, bool invertX, bool invertY,
        Curve? curve, double deadzoneMin, double deadzoneMax, DeadzoneShape shape)
    {
        double x =  accX * sensX * SensitivityUnit;
        double y = -accY * sensY * SensitivityUnit;
        if (invertX) x = -x;
        if (invertY) y = -y;
        if (!double.IsFinite(x) || !double.IsFinite(y)) return (0, 0);

        var (lo, hi) = DeadzoneRange(deadzoneMin, deadzoneMax);

        if (shape == DeadzoneShape.Circular)
        {
            double m = Math.Sqrt(x * x + y * y);
            if (m < 1e-9) return (0, 0);
            double outM = Remap(Math.Min(m, 1), curve, lo, hi);
            return (x / m * outM, y / m * outM);
        }

        return (Math.Sign(x) * Remap(Math.Min(Math.Abs(x), 1), curve, lo, hi),
                Math.Sign(y) * Remap(Math.Min(Math.Abs(y), 1), curve, lo, hi));
    }

    // Magnitude [0..1] -> curve -> [lo..hi] band of the game's live stick range.
    public static double Remap(double a, Curve? curve, double lo, double hi)
    {
        if (a < 1e-9) return 0;
        double shaped = curve?.Sample(a) ?? a;
        if (shaped <= 0) return 0;
        return lo + (hi - lo) * Math.Min(shaped, 1);
    }

    public static (double Lo, double Hi) DeadzoneRange(double min, double max)
    {
        double lo = double.IsFinite(min) ? Math.Clamp(min, 0, 0.9) : 0;
        double hi = double.IsFinite(max) ? Math.Clamp(max, 0.1, 1) : 1;
        if (hi < lo + 0.05) hi = Math.Min(1, lo + 0.05);
        return (lo, hi);
    }

    // Movement keys -> left stick, diagonal normalized to the unit circle.
    public static (double X, double Y) Digital(bool up, bool down, bool left, bool right)
    {
        double x = (right ? 1 : 0) - (left ? 1 : 0);
        double y = (up ? 1 : 0) - (down ? 1 : 0);
        double len = Math.Sqrt(x * x + y * y);
        return len > 1 ? (x / len, y / len) : (x, y);
    }

    public static (double X, double Y) Movement(bool up, bool down, bool left, bool right, Profile p) =>
        p.DoubleMovement
            ? Movement(up, down, left, right, p.MoveForwardDiagonalDeg, p.MoveStrafeDeg, p.MoveBackDiagonalDeg, p.MoveTiltPercent)
            : Digital(up, down, left, right);

    // Movement angles ("double movement"). Angles in degrees from straight ahead (0)
    // towards the held side key; 180 is straight back. Opposite keys cancel out.
    // Result is on a circle of radius tiltPercent / 100.
    public static (double X, double Y) Movement(bool up, bool down, bool left, bool right,
        double forwardDiagonalDeg, double strafeDeg, double backDiagonalDeg, double tiltPercent)
    {
        int side = (right ? 1 : 0) - (left ? 1 : 0);
        int fwd  = (up ? 1 : 0) - (down ? 1 : 0);
        if (side == 0 && fwd == 0) return (0, 0);

        double deg = (fwd, side == 0) switch
        {
            (1, true)  => 0,
            (-1, true) => 180,
            (1, _)     => forwardDiagonalDeg,
            (-1, _)    => backDiagonalDeg,
            _          => strafeDeg,
        };
        double m = (double.IsFinite(tiltPercent) ? Math.Clamp(tiltPercent, 0, 100) : 100) / 100.0;
        double rad = (double.IsFinite(deg) ? Math.Clamp(deg, 0, 180) : 0) * Math.PI / 180.0;
        double x = Math.Sin(rad) * m * (side < 0 ? -1 : 1);
        double y = Math.Cos(rad) * m;
        return (Math.Abs(x) < 1e-12 ? 0 : x, Math.Abs(y) < 1e-12 ? 0 : y);
    }

    // Decay rate the "smoothing off" window is scaled to, so turning smoothing off keeps
    // the same sensitivity as smoothing on at its default (35 per second).
    public const double ReferenceDecayHz = 35.0;

    // Length of the "smoothing off" window: four mouse reports, at least 8 ms, at most 32 ms.
    public static double RawWindowSeconds(int pollingHz)
    {
        double hz = pollingHz > 0 ? pollingHz : 1000;
        return Math.Clamp(4.0 / hz, 0.008, 0.032);
    }

    public static (double X, double Y) ClampToCircle(double x, double y)
    {
        double m = x * x + y * y;
        if (m <= 1) return (x, y);
        double k = 1 / Math.Sqrt(m);
        return (x * k, y * k);
    }

    public static short ToAxis(double v) => (short)Math.Clamp(Math.Round(v * 32767), -32767, 32767);
}
