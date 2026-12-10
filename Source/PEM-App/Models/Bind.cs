using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace CodKbmBridge.Models;

public sealed class InputTrigger
{
    public InputKind Kind { get; set; } = InputKind.None;
    public ushort    Code { get; set; }                           // scan code (0xE000 = extended) or mouse button id
    public List<ushort> Modifiers { get; set; } = new();          // chord modifiers (Shift/Ctrl/Alt)

    [JsonIgnore] public bool IsEmpty => Kind == InputKind.None;

    public bool SameAs(InputTrigger o) =>
        Kind == o.Kind && Code == o.Code &&
        Modifiers.OrderBy(m => m).SequenceEqual(o.Modifiers.OrderBy(m => m));

    public InputTrigger Clone() => new() { Kind = Kind, Code = Code, Modifiers = new List<ushort>(Modifiers) };

    public string Describe()
    {
        return Kind switch
        {
            InputKind.Key            => KeyNames.FromScan(Code),
            InputKind.MouseButton    => MouseNames.FromId(Code),
            InputKind.MouseWheelUp   => Services.Loc.T("S.Mouse.WheelUp"),
            InputKind.MouseWheelDown => Services.Loc.T("S.Mouse.WheelDown"),
            InputKind.Chord          => string.Join(" + ", Modifiers.Select(KeyNames.FromScan)) + " + " + KeyNames.FromScan(Code),
            _                        => "—",
        };
    }
}

public sealed class Bind
{
    // Controller input this bind presses.
    public PadControl Control { get; set; } = PadControl.None;

    // v0.1.1 field, read only to migrate old configs (see AppConfig.Migrate).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public PadAction Action { get; set; } = PadAction.None;

    public InputTrigger Trigger { get; set; } = new();
    public BindMode Mode { get; set; } = BindMode.Hold;
    public double RapidHz { get; set; } = 15.0;          // RapidFire rate
    public int LongPressMs { get; set; } = 300;          // LongPress hold time
    public bool Enabled { get; set; } = true;

    // Position in its controller input's key list: 0 = top = highest priority.
    // When one key is in the lists of two inputs, the one where it sits higher wins.
    public int Rank { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MacroName { get; set; }

    public Bind Clone() => new()
    {
        Control = Control, Trigger = Trigger.Clone(), Mode = Mode, RapidHz = RapidHz,
        LongPressMs = LongPressMs, Enabled = Enabled, Rank = Rank, MacroName = MacroName,
    };
}
