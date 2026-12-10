namespace CodKbmBridge.Models;

// Starter key map for the "Default" controller layout used by Call of Duty:
// A jump, B crouch, X reload/interact, Y swap weapon, LB tactical, RB lethal,
// LT aim, RT fire, L3 sprint, R3 melee.
internal static class DefaultProfile
{
    public static Profile BuildCod()
    {
        var p = new Profile
        {
            Name = "Call of Duty (default)",
            AutoSwitchExe = "cod.exe",
        };

        void B(PadControl c, InputKind k, ushort code, BindMode mode = BindMode.Hold)
        {
            int rank = 0;
            foreach (var b in p.Binds) if (b.Control == c) rank++;
            p.Binds.Add(new Bind
            {
                Control = c,
                Trigger = new InputTrigger { Kind = k, Code = code },
                Rank = rank,
                Mode = mode,
            });
        }

        // Movement (WASD) on the left stick
        B(PadControl.LeftStickUp,    InputKind.Key, 0x11);     // W
        B(PadControl.LeftStickLeft,  InputKind.Key, 0x1E);     // A
        B(PadControl.LeftStickDown,  InputKind.Key, 0x1F);     // S
        B(PadControl.LeftStickRight, InputKind.Key, 0x20);     // D

        // Fire / aim on the mouse
        B(PadControl.RT, InputKind.MouseButton, 1);            // left mouse
        B(PadControl.LT, InputKind.MouseButton, 2);            // right mouse

        B(PadControl.A,  InputKind.Key, 0x39);                 // Space
        B(PadControl.B,  InputKind.Key, 0x2E);                 // C
        B(PadControl.LS, InputKind.Key, 0x2A);                 // LShift
        B(PadControl.RS, InputKind.Key, 0x2F);                 // V
        B(PadControl.X,  InputKind.Key, 0x13);                 // R
        B(PadControl.X,  InputKind.Key, 0x21);                 // F (second key on X)
        B(PadControl.Y,  InputKind.Key, 0x10);                 // Q
        B(PadControl.LB, InputKind.Key, 0x22);                 // G
        B(PadControl.RB, InputKind.Key, 0x30);                 // B

        B(PadControl.DPadUp,    InputKind.Key, 0x02);          // 1
        B(PadControl.DPadRight, InputKind.Key, 0x03);          // 2
        B(PadControl.DPadLeft,  InputKind.Key, 0x04);          // 3
        B(PadControl.DPadDown,  InputKind.Key, 0x05);          // 4

        B(PadControl.Start, InputKind.Key, 0x01);              // Esc
        B(PadControl.Back,  InputKind.Key, 0x0F);              // Tab

        p.LookCurve.Commit();
        return p;
    }
}
