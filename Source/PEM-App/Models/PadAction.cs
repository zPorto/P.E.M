namespace CodKbmBridge.Models;

// The virtual controller's inputs. A bind presses one of these; the game decides
// what each one does (Jump, Reload, ...) through its own button layout.
// Saved by name in config.json, so the order can change freely.
public enum PadControl
{
    None,
    A, B, X, Y,
    LB, RB, LT, RT,
    LS, RS,
    DPadUp, DPadDown, DPadLeft, DPadRight,
    Start, Back,
    LeftStickUp, LeftStickDown, LeftStickLeft, LeftStickRight,
    RightStickUp, RightStickDown, RightStickLeft, RightStickRight,
    Macro1, Macro2, Macro3, Macro4,     // v0.1.2 macro keys; migrated to macro triggers on load
}

// Game-level action names from v0.1.1. Still used by macro steps (the AI prompt
// speaks in these names) and to migrate v0.1.1 configs, which stored them as numbers:
// never reorder or remove a value.
public enum PadAction
{
    None,
    Fire, Ads,
    Jump, Crouch, Reload, Swap, Melee, Use,
    Tactical, Lethal, Equipment,
    Sprint,
    DPadUp, DPadDown, DPadLeft, DPadRight,
    Start, Back,
    MoveForward, MoveBack, MoveLeft, MoveRight,
    LookUp, LookDown, LookLeft, LookRight,
    ToggleArm,
    Macro1, Macro2, Macro3, Macro4,
}

// How a key drives its controller input. v0.1.1 configs stored these as numbers:
// append new values at the end only.
public enum BindMode
{
    Hold,           // pressed while the key is held
    Toggle,         // first press holds it, next press releases it
    Tap,            // short press on key-down, whatever the key does next
    RapidFire,      // repeats press/release at RapidHz while the key is held
    Turbo,          // v0.1.1 alias of RapidFire; migrated on load
    LongPress,      // pressed only after the key has been held for LongPressMs
}

public enum InputKind
{
    None,
    Key,            // keyboard scan code (bit 0xE000 = extended E0 key)
    MouseButton,    // 1=LMB 2=RMB 3=MMB 4=Mouse4 5=Mouse5
    MouseWheelUp,
    MouseWheelDown,
    Chord,          // modifier(s) + key
}

public static class PadControls
{
    // Order used on the Binds page and in pickers (macro keys are gone: macros have their own triggers).
    public static readonly PadControl[] All =
    {
        PadControl.LeftStickUp, PadControl.LeftStickDown, PadControl.LeftStickLeft, PadControl.LeftStickRight, PadControl.LS,
        PadControl.RightStickUp, PadControl.RightStickDown, PadControl.RightStickLeft, PadControl.RightStickRight, PadControl.RS,
        PadControl.A, PadControl.B, PadControl.X, PadControl.Y,
        PadControl.LB, PadControl.RB, PadControl.LT, PadControl.RT,
        PadControl.DPadUp, PadControl.DPadDown, PadControl.DPadLeft, PadControl.DPadRight,
        PadControl.Start, PadControl.Back,
    };

    public static bool IsMacro(PadControl c) => c is PadControl.Macro1 or PadControl.Macro2 or PadControl.Macro3 or PadControl.Macro4;

    public static bool IsLeftStickDirection(PadControl c) =>
        c is PadControl.LeftStickUp or PadControl.LeftStickDown or PadControl.LeftStickLeft or PadControl.LeftStickRight;

    public static bool IsRightStickDirection(PadControl c) =>
        c is PadControl.RightStickUp or PadControl.RightStickDown or PadControl.RightStickLeft or PadControl.RightStickRight;

    public static PadControl FromLegacy(PadAction a) => a switch
    {
        PadAction.Fire        => PadControl.RT,
        PadAction.Ads         => PadControl.LT,
        PadAction.Jump        => PadControl.A,
        PadAction.Crouch      => PadControl.B,
        PadAction.Reload      => PadControl.X,
        PadAction.Use         => PadControl.X,
        PadAction.Swap        => PadControl.Y,
        PadAction.Melee       => PadControl.RS,
        PadAction.Sprint      => PadControl.LS,
        PadAction.Tactical    => PadControl.LB,
        PadAction.Lethal      => PadControl.RB,
        PadAction.Equipment   => PadControl.RB,
        PadAction.DPadUp      => PadControl.DPadUp,
        PadAction.DPadDown    => PadControl.DPadDown,
        PadAction.DPadLeft    => PadControl.DPadLeft,
        PadAction.DPadRight   => PadControl.DPadRight,
        PadAction.Start       => PadControl.Start,
        PadAction.Back        => PadControl.Back,
        PadAction.MoveForward => PadControl.LeftStickUp,
        PadAction.MoveBack    => PadControl.LeftStickDown,
        PadAction.MoveLeft    => PadControl.LeftStickLeft,
        PadAction.MoveRight   => PadControl.LeftStickRight,
        PadAction.LookUp      => PadControl.RightStickUp,
        PadAction.LookDown    => PadControl.RightStickDown,
        PadAction.LookLeft    => PadControl.RightStickLeft,
        PadAction.LookRight   => PadControl.RightStickRight,
        PadAction.Macro1      => PadControl.Macro1,
        PadAction.Macro2      => PadControl.Macro2,
        PadAction.Macro3      => PadControl.Macro3,
        PadAction.Macro4      => PadControl.Macro4,
        _                     => PadControl.None,
    };
}
