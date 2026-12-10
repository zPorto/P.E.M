using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CodKbmBridge.Models;

// Extra rule checked when the macro's trigger fires. ArmedOnly and Always behave the
// same (P.E.M only reads keys while armed); both are kept so older files still load.
public enum MacroCondition
{
    Always,
    ArmedOnly,
    AdsOnly,
    WhileFiring,
    NotFiring,
}

// v0.1.2 trigger style, read only to migrate old macro files (see MacroRules.Normalize).
public enum MacroTriggerStyle
{
    Toggle,
    Hold,
}

// How the trigger runs the macro.
public enum MacroActivation
{
    WhileHeld,      // runs while the trigger is held, stops on release
    Toggle,         // first press starts it, next press stops it
    OncePerPress,   // each press plays it (LoopCount times) to the end
}

// What starts the macro.
public enum MacroSource
{
    Key,            // a keyboard key, mouse button, wheel step or key combination
    Controller,     // a controller input becoming active (e.g. RT = fire)
}

public sealed class MacroStep
{
    // Controller input the step presses. Stick directions push the stick by Percent;
    // LT / RT are pressed by Percent; buttons ignore Percent.
    public PadControl Control { get; set; } = PadControl.None;
    public int Percent { get; set; } = 100;

    public int DelayMs { get; set; }                 // wait before this step starts
    public int HoldMs  { get; set; } = 30;           // how long it is held
    public bool UntilReleased { get; set; }          // hold until the macro stops instead of HoldMs
    public bool WithPrevious { get; set; }           // starts together with the step above

    // ---- v0.1.2 fields, read only to migrate old macro files ----
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public PadAction Action { get; set; } = PadAction.None;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public byte? LeftTrigger { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public byte? RightTrigger { get; set; }

    public MacroStep Clone() => new()
    {
        Control = Control, Percent = Percent, DelayMs = DelayMs, HoldMs = HoldMs,
        UntilReleased = UntilReleased, WithPrevious = WithPrevious,
    };
}

public sealed class Macro
{
    public string Name { get; set; } = "Macro";
    public bool Enabled { get; set; } = true;
    public string? Description { get; set; }

    public MacroSource Source { get; set; } = MacroSource.Key;
    public InputTrigger Key { get; set; } = new();                 // Source == Key
    public PadControl Control { get; set; } = PadControl.None;     // Source == Controller

    public MacroActivation Activation { get; set; } = MacroActivation.WhileHeld;
    public int LoopCount { get; set; } = 1;                        // 0 = repeat until stopped
    public MacroCondition Condition { get; set; } = MacroCondition.Always;
    public List<MacroStep> Steps { get; set; } = new();

    // v0.1.2 field ("Toggle" / "Hold"), read only to migrate old macro files.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MacroTriggerStyle? Trigger { get; set; }

    // File the macro was loaded from or saved to (not part of the file).
    [JsonIgnore] public string? FileName { get; set; }

    public Macro Clone() => new()
    {
        Name = Name, Enabled = Enabled, Description = Description, Source = Source,
        Key = Key.Clone(), Control = Control, Activation = Activation, LoopCount = LoopCount,
        Condition = Condition, Steps = Steps.ConvertAll(s => s.Clone()), FileName = FileName,
    };
}
