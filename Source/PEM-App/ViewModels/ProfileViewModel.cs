using System;
using System.Collections.Generic;
using CodKbmBridge.Mapping;
using CodKbmBridge.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CodKbmBridge.ViewModels;

public partial class ProfileViewModel : ObservableObject
{
    public Profile Model { get; }

    // Raised after any persisted setting changed (MainViewModel saves, debounced).
    public event Action? Changed;

    [ObservableProperty] private string name;
    [ObservableProperty] private string? autoSwitchExe;
    [ObservableProperty] private double sensitivityX;
    [ObservableProperty] private double sensitivityY;
    [ObservableProperty] private bool   linkSensitivity = true;
    [ObservableProperty] private int    mouseDpi;
    [ObservableProperty] private double accumulatorDecayHz;
    [ObservableProperty] private double deadzoneMin;
    [ObservableProperty] private double deadzoneMax;
    [ObservableProperty] private bool   deadzoneCircular;
    [ObservableProperty] private bool   invertLookX;
    [ObservableProperty] private bool   invertLookY;
    [ObservableProperty] private bool   doubleMovement;
    [ObservableProperty] private double moveForwardDiagonalDeg;
    [ObservableProperty] private double moveStrafeDeg;
    [ObservableProperty] private double moveBackDiagonalDeg;
    [ObservableProperty] private double moveTiltPercent;
    [ObservableProperty] private bool   smoothingEnabled;
    [ObservableProperty] private bool   useCustomCurve;
    [ObservableProperty] private CurvePreset curvePreset;
    [ObservableProperty] private double curveExponent;
    [ObservableProperty] private PadBrand brand;

    // Shown with a star in the lists; set by MainViewModel (AppConfig.DefaultProfileName).
    [ObservableProperty] private bool isDefault;

    // Raised when the curve points were replaced by a preset (the editor redraws).
    public event Action? CurveReplaced;

    public ProfileViewModel(Profile model)
    {
        Model = model;
        name = model.Name;
        autoSwitchExe = model.AutoSwitchExe;
        sensitivityX = model.SensitivityX;
        sensitivityY = model.SensitivityY;
        linkSensitivity = Math.Abs(model.SensitivityX - model.SensitivityY) < 1e-9;
        mouseDpi = model.MouseDpi;
        accumulatorDecayHz = model.AccumulatorDecayHz;
        deadzoneMin = model.DeadzoneMin;
        deadzoneMax = model.DeadzoneMax;
        deadzoneCircular = model.DeadzoneShape == DeadzoneShape.Circular;
        invertLookX = model.InvertLookX;
        invertLookY = model.InvertLookY;
        doubleMovement = model.DoubleMovement;
        moveForwardDiagonalDeg = model.MoveForwardDiagonalDeg;
        moveStrafeDeg = model.MoveStrafeDeg;
        moveBackDiagonalDeg = model.MoveBackDiagonalDeg;
        moveTiltPercent = model.MoveTiltPercent;
        smoothingEnabled = model.SmoothingEnabled;
        useCustomCurve = model.UseCustomCurve;
        curvePreset = model.CurvePreset;
        curveExponent = model.CurveExponent;
        brand = model.Brand;
    }

    public string DisplayName => IsDefault ? "★ " + Name : Name;
    partial void OnIsDefaultChanged(bool value) => OnPropertyChanged(nameof(DisplayName));

    public bool IsLinearPreset      => CurvePreset == CurvePreset.Linear;
    public bool IsExponentialPreset => CurvePreset == CurvePreset.Exponential;
    public bool IsCustomPreset      => CurvePreset == CurvePreset.Custom;

    // Replaces the drawn points with a preset shape.
    public void ApplyCurvePreset(CurvePreset preset)
    {
        if (preset == CurvePreset.Linear) Model.LookCurve.SetPoints(Curve.LinearPoints());
        else if (preset == CurvePreset.Exponential) Model.LookCurve.SetPoints(Curve.ExponentialPoints(CurveExponent));
        CurvePreset = preset;
        if (!UseCustomCurve && preset != CurvePreset.Custom) UseCustomCurve = true;
        CurveReplaced?.Invoke();
        Changed?.Invoke();
    }

    // Loads a saved curve (a copy, so editing it later does not change the saved one).
    public void LoadCurvePoints(IEnumerable<CurvePoint> points)
    {
        Model.LookCurve.SetPoints(Curve.Copy(points));
        CurvePreset = CurvePreset.Custom;
        if (!UseCustomCurve) UseCustomCurve = true;
        CurveReplaced?.Invoke();
        Changed?.Invoke();
    }

    // The player dragged a point: the curve no longer follows a preset.
    public void CurveEdited()
    {
        if (CurvePreset != CurvePreset.Custom) CurvePreset = CurvePreset.Custom;
        Changed?.Invoke();
    }

    public void SetMovementAngles(double forward, double strafe, double back)
    {
        MoveForwardDiagonalDeg = forward;
        MoveStrafeDeg = strafe;
        MoveBackDiagonalDeg = back;
    }

    public bool IsPlayStation
    {
        get => Brand == PadBrand.PlayStation;
        set { if (value) Brand = PadBrand.PlayStation; }
    }
    public bool IsXbox
    {
        get => Brand == PadBrand.Xbox;
        set { if (value) Brand = PadBrand.Xbox; }
    }

    public void NotifyChanged() => Changed?.Invoke();

    partial void OnNameChanged(string value)           { Model.Name = value; OnPropertyChanged(nameof(DisplayName)); Changed?.Invoke(); }
    partial void OnAutoSwitchExeChanged(string? value) { Model.AutoSwitchExe = string.IsNullOrWhiteSpace(value) ? null : value.Trim(); Changed?.Invoke(); }

    partial void OnSensitivityXChanged(double value)
    {
        Model.SensitivityX = SensitivityScale.Clean(value, Model.SensitivityX);
        if (LinkSensitivity && Math.Abs(SensitivityY - value) > 1e-9) SensitivityY = value;
        OnPropertyChanged(nameof(FeelText));
        Changed?.Invoke();
    }
    partial void OnSensitivityYChanged(double value)
    {
        Model.SensitivityY = SensitivityScale.Clean(value, Model.SensitivityY);
        if (LinkSensitivity && Math.Abs(SensitivityX - value) > 1e-9) SensitivityX = value;
        OnPropertyChanged(nameof(FeelText));
        Changed?.Invoke();
    }
    partial void OnMouseDpiChanged(int value)
    {
        Model.MouseDpi = SensitivityScale.CleanDpi(value);
        if (value != Model.MouseDpi) { MouseDpi = Model.MouseDpi; return; }   // out of range: show what was kept
        OnPropertyChanged(nameof(FeelText));
        Changed?.Invoke();
    }

    // "At 800 DPI: DPI × sensitivity = 9600 ..." for the Aim page, from the stored values.
    public string FeelText
    {
        get
        {
            double s = Model.SensitivityX;
            double ips = SensitivityScale.FullStickInchesPerSecond(s, Model.MouseDpi);
            return Services.Loc.F("S.Aim.SensFeel", Model.MouseDpi, Math.Round(s * Model.MouseDpi).ToString("0"),
                                  (ips * 2.54).ToString("0.#"), ips.ToString("0.#"));
        }
    }

    public void RefreshTexts() => OnPropertyChanged(nameof(FeelText));
    partial void OnLinkSensitivityChanged(bool value)
    {
        if (value && Math.Abs(SensitivityY - SensitivityX) > 1e-9) SensitivityY = SensitivityX;
    }

    partial void OnAccumulatorDecayHzChanged(double value) { Model.AccumulatorDecayHz = value; Changed?.Invoke(); }

    partial void OnDeadzoneMinChanged(double value)
    {
        Model.DeadzoneMin = value;
        if (DeadzoneMax < value + 0.05) DeadzoneMax = Math.Min(1, value + 0.05);
        Changed?.Invoke();
    }
    partial void OnDeadzoneMaxChanged(double value)
    {
        Model.DeadzoneMax = value;
        if (DeadzoneMin > value - 0.05) DeadzoneMin = Math.Max(0, value - 0.05);
        Changed?.Invoke();
    }
    partial void OnDeadzoneCircularChanged(bool value)
    {
        Model.DeadzoneShape = value ? DeadzoneShape.Circular : DeadzoneShape.Square;
        Changed?.Invoke();
    }

    partial void OnInvertLookXChanged(bool value)     { Model.InvertLookX = value; Changed?.Invoke(); }
    partial void OnInvertLookYChanged(bool value)     { Model.InvertLookY = value; Changed?.Invoke(); }
    partial void OnDoubleMovementChanged(bool value)  { Model.DoubleMovement = value; Changed?.Invoke(); }
    partial void OnUseCustomCurveChanged(bool value)  { Model.UseCustomCurve = value; Changed?.Invoke(); }
    partial void OnSmoothingEnabledChanged(bool value) { Model.SmoothingEnabled = value; Changed?.Invoke(); }

    partial void OnMoveForwardDiagonalDegChanged(double value) { Model.MoveForwardDiagonalDeg = Math.Clamp(Math.Round(value), 1, 89);  Changed?.Invoke(); }
    partial void OnMoveStrafeDegChanged(double value)          { Model.MoveStrafeDeg          = Math.Clamp(Math.Round(value), 1, 179); Changed?.Invoke(); }
    partial void OnMoveBackDiagonalDegChanged(double value)    { Model.MoveBackDiagonalDeg    = Math.Clamp(Math.Round(value), 91, 179); Changed?.Invoke(); }
    partial void OnMoveTiltPercentChanged(double value)        { Model.MoveTiltPercent        = Math.Clamp(Math.Round(value), 10, 100); Changed?.Invoke(); }

    partial void OnCurvePresetChanged(CurvePreset value)
    {
        Model.CurvePreset = value;
        OnPropertyChanged(nameof(IsLinearPreset));
        OnPropertyChanged(nameof(IsExponentialPreset));
        OnPropertyChanged(nameof(IsCustomPreset));
        Changed?.Invoke();
    }

    partial void OnCurveExponentChanged(double value)
    {
        Model.CurveExponent = Math.Round(Math.Clamp(value, 0.2, 5), 2);
        if (CurvePreset == CurvePreset.Exponential)
        {
            Model.LookCurve.SetPoints(Curve.ExponentialPoints(Model.CurveExponent));
            CurveReplaced?.Invoke();
        }
        Changed?.Invoke();
    }

    partial void OnBrandChanged(PadBrand value)
    {
        Model.Brand = value;
        OnPropertyChanged(nameof(IsPlayStation));
        OnPropertyChanged(nameof(IsXbox));
        Changed?.Invoke();
    }
}
