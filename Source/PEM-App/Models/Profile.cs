using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CodKbmBridge.Models;

public enum PadBrand { Xbox, PlayStation }

public enum DeadzoneShape { Circular, Square }

// Which shape the response curve was last given. Custom = the points as drawn.
public enum CurvePreset { Custom, Linear, Exponential }

public sealed class Profile
{
    public string Name { get; set; } = "Default";
    public string? AutoSwitchExe { get; set; }           // e.g. "cod.exe"

    // Aim sensitivity, separate for horizontal (X) and vertical (Y) mouse movement.
    // User scale: stick push per mouse count = value * Mapping.AimMath.SensitivityUnit.
    // Range and precision: Mapping.SensitivityScale (0.01 to 80, 3 significant digits).
    public double SensitivityX { get; set; } = 12.0;
    public double SensitivityY { get; set; } = 12.0;

    // The mouse's DPI as set in its own software (P.E.M cannot read it from the mouse).
    // Only for the Aim page readout and the DPI calculator; the aim itself uses raw counts.
    public int MouseDpi { get; set; } = Mapping.SensitivityScale.DefaultDpi;

    // How fast the right stick returns to center when the mouse stops (per second).
    public double AccumulatorDecayHz { get; set; } = 35.0;

    // Off: the right stick follows only the last few milliseconds of mouse movement
    // (Mapping.VelocityWindow) and does not glide after the mouse stops.
    public bool SmoothingEnabled { get; set; } = true;

    // Deadzone compensation. Any aim movement starts at DeadzoneMin (match the game's
    // minimum stick deadzone) and full mouse speed reaches DeadzoneMax (match the
    // game's maximum stick deadzone). JSON name kept from v0.1.1 ("AntiDeadzone").
    [JsonPropertyName("AntiDeadzone")]
    public double DeadzoneMin { get; set; } = 0.14;
    public double DeadzoneMax { get; set; } = 1.0;
    public DeadzoneShape DeadzoneShape { get; set; } = DeadzoneShape.Circular;

    public bool InvertLookY { get; set; } = false;
    public bool InvertLookX { get; set; } = false;

    // Double movement (movement angles): the movement keys push the left stick at
    // custom angles instead of the fixed 0 / 45 / 90 / 135 / 180 degrees.
    // Angles are measured from straight ahead (0) towards the side key that is held.
    public bool DoubleMovement { get; set; } = false;
    public double MoveForwardDiagonalDeg { get; set; } = 65;    // W + A / W + D
    public double MoveStrafeDeg          { get; set; } = 90;    // A / D alone
    public double MoveBackDiagonalDeg    { get; set; } = 135;   // S + A / S + D
    public double MoveTiltPercent        { get; set; } = 100;   // how far the stick is pushed

    // Custom response curve. Off = straight (linear) response.
    public bool UseCustomCurve { get; set; } = false;
    public Curve LookCurve { get; set; } = new();
    public CurvePreset CurvePreset { get; set; } = CurvePreset.Custom;
    public double CurveExponent { get; set; } = 2.0;           // used by the Exponential preset

    // Binds: each controller input has an ordered key list (Bind.Rank).
    public List<Bind> Binds { get; set; } = new();

    // v0.1.2 kept macros inside each profile; they are moved to the macro folder
    // on load (Services.MacroLibrary.MigrateFromProfiles) and not written back.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<Macro>? Macros { get; set; }

    public PadBrand Brand { get; set; } = PadBrand.Xbox;

    // ---- v0.1.1 fields, read only to migrate old configs (AppConfig.Migrate) ----
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? HipSensitivity { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? AdsSensitivity { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? CircularClamp { get; set; }
}
