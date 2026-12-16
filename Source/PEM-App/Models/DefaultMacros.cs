using System.Collections.Generic;
using CodKbmBridge.Services;

namespace CodKbmBridge.Models;

// Macros added to the macro folder by P.E.M. Since = the DefaultMacros.Version that first
// added it: 1 = v0.1.3 (parachute look), 2 = v0.2.0 (A+D rotational aim assist). A macro is
// added once; one the user deleted or renamed is not added again.
internal static class DefaultMacros
{
    public const int Version = 2;

    public static List<(Macro Macro, int Since)> Build() => new()
    {
        (ParachuteLook("S.DefMacro.ParachuteLeft",  0xE04B, PadControl.RightStickLeft), 1),   // Left arrow
        (ParachuteLook("S.DefMacro.ParachuteRight", 0xE04D, PadControl.RightStickRight), 1),  // Right arrow
        (ParachuteLook("S.DefMacro.ParachuteUp",    0xE048, PadControl.RightStickUp), 1),     // Up arrow
        (ParachuteLook("S.DefMacro.ParachuteDown",  0xE050, PadControl.RightStickDown), 1),   // Down arrow
        (RotationalAimAssist(), 2),
    };

    // While the right mouse button is held (aiming), the left stick moves 30% left and right
    // in turn (40 ms each, 20 ms apart), a small strafe that keeps rotational aim assist active.
    private static Macro RotationalAimAssist() => new()
    {
        Name = Loc.T("S.DefMacro.RotAssist"),
        Description = Loc.T("S.DefMacro.RotAssistDesc"),
        Source = MacroSource.Key,
        Key = new InputTrigger { Kind = InputKind.MouseButton, Code = 2 },   // Right mouse button
        Activation = MacroActivation.WhileHeld,
        LoopCount = 0,
        Condition = MacroCondition.Always,
        Steps = new List<MacroStep>
        {
            new() { Control = PadControl.LeftStickLeft,  Percent = 30, DelayMs = 0,  HoldMs = 40 },
            new() { Control = PadControl.LeftStickRight, Percent = 30, DelayMs = 20, HoldMs = 40 },
            new() { Control = PadControl.LeftStickLeft,  Percent = 30, DelayMs = 20, HoldMs = 40 },
            new() { Control = PadControl.LeftStickRight, Percent = 30, DelayMs = 20, HoldMs = 40 },
        },
    };

    // While the arrow key is held, the right stick is pushed all the way in that direction,
    // so the camera turns at the game's fastest controller look speed.
    private static Macro ParachuteLook(string nameKey, ushort arrowScan, PadControl direction) => new()
    {
        Name = Loc.T(nameKey),
        Description = Loc.T("S.DefMacro.ParachuteDesc"),
        Source = MacroSource.Key,
        Key = new InputTrigger { Kind = InputKind.Key, Code = arrowScan },
        Activation = MacroActivation.WhileHeld,
        LoopCount = 1,
        Condition = MacroCondition.Always,
        Steps = new List<MacroStep>
        {
            new() { Control = direction, Percent = 100, UntilReleased = true, HoldMs = 30 },
        },
    };
}
