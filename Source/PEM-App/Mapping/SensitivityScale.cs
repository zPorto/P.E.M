using System;
using System.Globalization;

namespace CodKbmBridge.Mapping;

// P.E.M sensitivity: stick push per mouse count = value × AimMath.SensitivityUnit.
// Kept to 3 significant digits (12.3, 1.23, 0.123), so one step is at most 1 % at any size,
// between Min and Max: every DPI from 100 to 32 000 can reach the same aim speed.
// The Aim page slider works on log10 of the value, so equal slider distance is an equal
// percentage change whatever the DPI.
public static class SensitivityScale
{
    public const double Min = 0.01;
    public const double Max = 80;
    public const double Default = 12;
    public const int SignificantDigits = 3;

    public const int MinDpi = 100;
    public const int MaxDpi = 32000;
    public const int DefaultDpi = 800;

    public static double SliderMin => Math.Log10(Min);
    public static double SliderMax => Math.Log10(Max);
    public static readonly double SliderSmallChange = Math.Log10(1.01);   // 1 %
    public static readonly double SliderLargeChange = Math.Log10(1.10);   // 10 %

    // In range and rounded to 3 significant digits; non-finite or non-positive -> fallback.
    public static double Clean(double v, double fallback = Default)
    {
        if (!double.IsFinite(v) || v <= 0) return fallback;
        return RoundSignificant(Math.Clamp(v, Min, Max));
    }

    public static double RoundSignificant(double v, int digits = SignificantDigits)
    {
        if (!double.IsFinite(v) || v == 0) return v;
        int decimals = digits - 1 - (int)Math.Floor(Math.Log10(Math.Abs(v)));
        return decimals >= 0
            ? Math.Round(v, Math.Min(decimals, 15), MidpointRounding.AwayFromZero)
            : Math.Round(v / Math.Pow(10, -decimals), MidpointRounding.AwayFromZero) * Math.Pow(10, -decimals);
    }

    // Shows exactly the stored digits: "12.3", "1.23", "0.123", "0.0123".
    public static string Format(double v, CultureInfo? culture = null)
    {
        if (!double.IsFinite(v) || v <= 0) return "";
        int decimals = Math.Clamp(SignificantDigits - 1 - (int)Math.Floor(Math.Log10(v)), 0, 6);
        return RoundSignificant(v).ToString("F" + decimals, culture ?? CultureInfo.CurrentCulture);
    }

    // Accepts "0,5" as well as "0.5" whatever the language.
    public static bool TryParse(string? text, CultureInfo? culture, out double value)
    {
        text = (text ?? "").Trim();
        if (double.TryParse(text, NumberStyles.Float, culture ?? CultureInfo.CurrentCulture, out value)) return true;
        return double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    public static double ToSlider(double v) => Math.Log10(Clean(v));
    public static double FromSlider(double x) => Clean(Math.Pow(10, x));

    public static int CleanDpi(int dpi) => dpi is >= MinDpi and <= MaxDpi ? dpi : DefaultDpi;

    // Hand speed (inches per second) at which the stick reaches full push; faster mouse
    // movement turns no faster. Counts per second × sensitivity × unit / decay = stick.
    public static double FullStickInchesPerSecond(double sensitivity, int dpi) =>
        double.IsFinite(sensitivity) && sensitivity > 0 && dpi > 0
            ? AimMath.ReferenceDecayHz / AimMath.SensitivityUnit / (sensitivity * dpi)
            : double.NaN;
}
