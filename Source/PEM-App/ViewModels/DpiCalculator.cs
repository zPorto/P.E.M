using System;
using CodKbmBridge.Mapping;
using CodKbmBridge.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CodKbmBridge.ViewModels;

// "Same aim speed at another DPI": P.E.M's stick push depends only on mouse counts ×
// sensitivity, so DPI × sensitivity must stay the same.
public partial class DpiCalculator : ObservableObject
{
    public const double MinSensitivity = 0.5;   // same limits as the Aim page
    public const double MaxSensitivity = 80;
    public const int MinDpi = 100, MaxDpi = 32000;

    [ObservableProperty] private double sensitivity;
    [ObservableProperty] private int currentDpi = 800;
    [ObservableProperty] private int newDpi = 1600;

    public DpiCalculator(double sensitivity)
    {
        this.sensitivity = sensitivity;
    }

    public enum Fit { Ok, BelowMin, AboveMax, Invalid }

    // Exact = the sensitivity that keeps DPI × sensitivity. Rounded = what P.E.M can be set
    // to (one decimal, within its range). ErrorPercent = how much faster (+) or slower (−)
    // the rounded value is than the exact one.
    public static (double Exact, double Rounded, double ErrorPercent, Fit Fit) Compute(double sensitivity, int fromDpi, int toDpi)
    {
        if (!double.IsFinite(sensitivity) || sensitivity <= 0 ||
            fromDpi is < MinDpi or > MaxDpi || toDpi is < MinDpi or > MaxDpi)
            return (double.NaN, double.NaN, double.NaN, Fit.Invalid);
        double exact = sensitivity * fromDpi / toDpi;
        double rounded = Math.Round(Math.Clamp(exact, MinSensitivity, MaxSensitivity), 1, MidpointRounding.AwayFromZero);
        var fit = exact < MinSensitivity - 1e-9 ? Fit.BelowMin : exact > MaxSensitivity + 1e-9 ? Fit.AboveMax : Fit.Ok;
        return (exact, rounded, (rounded / exact - 1) * 100, fit);
    }

    public (double Exact, double Rounded, double ErrorPercent, Fit Fit) Result => Compute(Sensitivity, CurrentDpi, NewDpi);

    public bool CanApply => Result.Fit is Fit.Ok or Fit.BelowMin or Fit.AboveMax;

    public string EdpiText => Result.Fit == Fit.Invalid
        ? Loc.T("S.Dpi.Invalid")
        : Loc.F("S.Dpi.Edpi", Math.Round(Sensitivity * CurrentDpi, 1), Math.Round(Result.Rounded * NewDpi, 1));

    public string ResultText
    {
        get
        {
            var r = Result;
            return r.Fit switch
            {
                Fit.Invalid  => Loc.F("S.Dpi.InvalidRange", MinDpi, MaxDpi),
                Fit.BelowMin => Loc.F("S.Dpi.BelowMin", r.Exact.ToString("0.###"), MinSensitivity, r.ErrorPercent.ToString("+0;-0")),
                Fit.AboveMax => Loc.F("S.Dpi.AboveMax", r.Exact.ToString("0.###"), MaxSensitivity),
                _ when Math.Abs(r.ErrorPercent) >= 1
                             => Loc.F("S.Dpi.ResultRounded", r.Rounded.ToString("0.0"), r.Exact.ToString("0.###"), r.ErrorPercent.ToString("+0;-0")),
                _            => Loc.F("S.Dpi.Result", r.Rounded.ToString("0.0")),
            };
        }
    }

    public bool IsWarning => Result.Fit is not Fit.Ok;

    // Hand speed (inches per second) at which the stick reaches full push; faster mouse
    // movement turns no faster. Counts per second × sensitivity × unit / decay = stick.
    public static double FullStickInchesPerSecond(double sensitivity, int dpi) =>
        double.IsFinite(sensitivity) && sensitivity > 0 && dpi > 0
            ? AimMath.ReferenceDecayHz / AimMath.SensitivityUnit / (sensitivity * dpi)
            : double.NaN;

    public string CapText
    {
        get
        {
            var r = Result;
            if (r.Fit == Fit.Invalid) return "";
            double now = FullStickInchesPerSecond(Sensitivity, CurrentDpi);
            double next = FullStickInchesPerSecond(r.Rounded, NewDpi);
            return Loc.F("S.Dpi.Cap", now.ToString("0"), (now * 2.54).ToString("0"), next.ToString("0"), (next * 2.54).ToString("0"));
        }
    }

    partial void OnSensitivityChanged(double value) => Refresh();
    partial void OnCurrentDpiChanged(int value) => Refresh();
    partial void OnNewDpiChanged(int value) => Refresh();

    public void Refresh()
    {
        OnPropertyChanged(nameof(Result));
        OnPropertyChanged(nameof(EdpiText));
        OnPropertyChanged(nameof(ResultText));
        OnPropertyChanged(nameof(IsWarning));
        OnPropertyChanged(nameof(CanApply));
        OnPropertyChanged(nameof(CapText));
    }
}
