using System.Collections.Generic;
using CodKbmBridge.Services;

namespace CodKbmBridge.Models;

// Macros added to the macro folder the first time v0.1.3 starts.
internal static class DefaultMacros
{
    public static List<Macro> Build() => new()
    {
        ParachuteLook("S.DefMacro.ParachuteLeft",  0xE04B, PadControl.RightStickLeft),   // Left arrow
        ParachuteLook("S.DefMacro.ParachuteRight", 0xE04D, PadControl.RightStickRight),  // Right arrow
        ParachuteLook("S.DefMacro.ParachuteUp",    0xE048, PadControl.RightStickUp),     // Up arrow
        ParachuteLook("S.DefMacro.ParachuteDown",  0xE050, PadControl.RightStickDown),   // Down arrow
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
