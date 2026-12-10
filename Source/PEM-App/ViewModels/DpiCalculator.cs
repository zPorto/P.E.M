using System;
using System.Collections.Generic;
using CodKbmBridge.Mapping;
using CodKbmBridge.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CodKbmBridge.ViewModels;

// "Same aim speed at another DPI": P.E.M's stick push depends only on mouse counts ×
// sensitivity, so DPI × sensitivity must stay the same. Starts from the active profile's
// sensitivity and mouse DPI; Apply (MainViewModel) writes the result and the new DPI back.
public partial class DpiCalculator : ObservableObject
{
    public const double MinSensitivity = SensitivityScale.Min;   // same limits as the Aim page
    public const double MaxSensitivity = SensitivityScale.Max;
    public const int MinDpi = SensitivityScale.MinDpi, MaxDpi = SensitivityScale.MaxDpi;

    // Common mouse DPI steps, offered as one-click choices for the new DPI.
    public static readonly IReadOnlyList<int> PresetDpis = new[] { 400, 800, 1200, 1600, 3200, 6400, 12800, 25600 };
    public IReadOnlyList<int> Presets => PresetDpis;

    [ObservableProperty] private double sensitivity;
    [ObservableProperty] private int currentDpi = SensitivityScale.DefaultDpi;
    [ObservableProperty] private int newDpi = 1600;

    public DpiCalculator(double sensitivity, int currentDpi = SensitivityScale.DefaultDpi)
    {
        this.sensitivity = sensitivity;
        this.currentDpi = SensitivityScale.CleanDpi(currentDpi);
        newDpi = this.currentDpi == 1600 ? 800 : 1600;
    }

    public enum Fit { Ok, BelowMin, AboveMax, Invalid }

    // Exact = the sensitivity that keeps DPI × sensitivity. Rounded = what P.E.M can be set
    // to (3 significant digits, within its range). ErrorPercent = how much faster (+) or
    // slower (−) the rounded value is than the exact one.
    public static (double Exact, double Rounded, double ErrorPercent, Fit Fit) Compute(double sensitivity, int fromDpi, int toDpi)
    {
        if (!double.IsFinite(sensitivity) || sensitivity <= 0 ||
            fromDpi is < MinDpi or > MaxDpi || toDpi is < MinDpi or > MaxDpi)
            return (double.NaN, double.NaN, double.NaN, Fit.Invalid);
        double exact = sensitivity * fromDpi / toDpi;
        double rounded = SensitivityScale.Clean(exact);
        var fit = exact < MinSensitivity - 1e-12 ? Fit.BelowMin : exact > MaxSensitivity + 1e-9 ? Fit.AboveMax : Fit.Ok;
        return (exact, rounded, (rounded / exact - 1) * 100, fit);
    }

    public (double Exact, double Rounded, double ErrorPercent, Fit Fit) Result => Compute(Sensitivity, CurrentDpi, NewDpi);

    // DPI and sensitivity are multiplied by the same factor (Y follows X by it too).
    public double Ratio => Result.Fit == Fit.Invalid ? double.NaN : (double)CurrentDpi / NewDpi;

    public bool CanApply => Result.Fit is Fit.Ok or Fit.BelowMin or Fit.AboveMax;

    public bool IsSameDpi => CurrentDpi == NewDpi;

    public string EdpiText => Result.Fit == Fit.Invalid
        ? Loc.T("S.Dpi.Invalid")
        : Loc.F("S.Dpi.Edpi", Math.Round(Sensitivity * CurrentDpi).ToString("0"), Math.Round(Result.Rounded * NewDpi).ToString("0"));

    public string ResultText
    {
        get
        {
            var r = Result;
            return r.Fit switch
            {
                Fit.Invalid  => Loc.F("S.Dpi.InvalidRange", MinDpi, MaxDpi),
                Fit.BelowMin => Loc.F("S.Dpi.BelowMin", SensitivityScale.Format(r.Exact), SensitivityScale.Format(MinSensitivity), r.ErrorPercent.ToString("+0;-0")),
                Fit.AboveMax => Loc.F("S.Dpi.AboveMax", SensitivityScale.Format(r.Exact), SensitivityScale.Format(MaxSensitivity)),
                _ when IsSameDpi => Loc.F("S.Dpi.SameDpi", SensitivityScale.Format(r.Rounded)),
                _ when Math.Abs(r.ErrorPercent) >= 0.5
                             => Loc.F("S.Dpi.ResultRounded", SensitivityScale.Format(r.Rounded), r.Exact.ToString("0.#####"), r.ErrorPercent.ToString("+0.0;-0.0")),
                _            => Loc.F("S.Dpi.Result", SensitivityScale.Format(r.Rounded), NewDpi),
            };
        }
    }

    public bool IsWarning => Result.Fit is not Fit.Ok;

    public static double FullStickInchesPerSecond(double sensitivity, int dpi) =>
        SensitivityScale.FullStickInchesPerSecond(sensitivity, dpi);

    public string CapText
    {
        get
        {
            var r = Result;
            if (r.Fit == Fit.Invalid) return "";
            double now = FullStickInchesPerSecond(Sensitivity, CurrentDpi);
            double next = FullStickInchesPerSecond(r.Rounded, NewDpi);
            return Loc.F("S.Dpi.Cap", now.ToString("0.#"), (now * 2.54).ToString("0.#"), next.ToString("0.#"), (next * 2.54).ToString("0.#"));
        }
    }

    [RelayCommand]
    private void PickNewDpi(int dpi) => NewDpi = dpi;

    partial void OnSensitivityChanged(double value) => Refresh();
    partial void OnCurrentDpiChanged(int value) => Refresh();
    partial void OnNewDpiChanged(int value) => Refresh();

    public void Refresh()
    {
        OnPropertyChanged(nameof(Result));
        OnPropertyChanged(nameof(Ratio));
        OnPropertyChanged(nameof(IsSameDpi));
        OnPropertyChanged(nameof(EdpiText));
        OnPropertyChanged(nameof(ResultText));
        OnPropertyChanged(nameof(IsWarning));
        OnPropertyChanged(nameof(CanApply));
        OnPropertyChanged(nameof(CapText));
    }
}
