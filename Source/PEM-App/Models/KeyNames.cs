namespace CodKbmBridge.Models;

// Scan code set 1 names (US layout). A code with bit 0xE000 is an extended (E0) key.
internal static class KeyNames
{
    public const ushort Extended = 0xE000;

    // Ctrl, Shift and Alt (left and right).
    public static bool IsModifier(ushort s) =>
        s is 0x1D or 0x2A or 0x36 or 0x38 or (0x1D | Extended) or (0x38 | Extended);

    public static string FromScan(ushort s)
    {
        if ((s & Extended) != 0)
        {
            return (s & 0xFF) switch
            {
                0x1C => "Num Enter", 0x1D => "RCtrl", 0x35 => "Num /", 0x38 => "RAlt",
                0x47 => "Home", 0x48 => "↑", 0x49 => "PgUp", 0x4B => "←", 0x4D => "→",
                0x4F => "End", 0x50 => "↓", 0x51 => "PgDn", 0x52 => "Insert", 0x53 => "Delete",
                0x5B => "LWin", 0x5C => "RWin", 0x5D => "Menu",
                var b => $"E0 {b:X2}",
            };
        }

        return s switch
        {
            0x01 => "Esc", 0x02 => "1", 0x03 => "2", 0x04 => "3", 0x05 => "4",
            0x06 => "5",   0x07 => "6", 0x08 => "7", 0x09 => "8", 0x0A => "9", 0x0B => "0",
            0x0C => "-",   0x0D => "=", 0x0E => "Backspace", 0x0F => "Tab",
            0x10 => "Q",   0x11 => "W", 0x12 => "E", 0x13 => "R", 0x14 => "T",
            0x15 => "Y",   0x16 => "U", 0x17 => "I", 0x18 => "O", 0x19 => "P",
            0x1A => "[",   0x1B => "]", 0x1C => "Enter", 0x1D => "LCtrl",
            0x1E => "A",   0x1F => "S", 0x20 => "D", 0x21 => "F", 0x22 => "G",
            0x23 => "H",   0x24 => "J", 0x25 => "K", 0x26 => "L",
            0x27 => ";",   0x28 => "'", 0x29 => "`", 0x2A => "LShift", 0x2B => "\\",
            0x2C => "Z",   0x2D => "X", 0x2E => "C", 0x2F => "V", 0x30 => "B",
            0x31 => "N",   0x32 => "M", 0x33 => ",", 0x34 => ".", 0x35 => "/",
            0x36 => "RShift", 0x37 => "Num *", 0x38 => "LAlt", 0x39 => "Space",
            0x3A => "Caps", 0x3B => "F1", 0x3C => "F2", 0x3D => "F3", 0x3E => "F4",
            0x3F => "F5",  0x40 => "F6", 0x41 => "F7", 0x42 => "F8", 0x43 => "F9",
            0x44 => "F10", 0x45 => "NumLock", 0x46 => "ScrollLock",
            0x47 => "Num 7", 0x48 => "Num 8", 0x49 => "Num 9", 0x4A => "Num -",
            0x4B => "Num 4", 0x4C => "Num 5", 0x4D => "Num 6", 0x4E => "Num +",
            0x4F => "Num 1", 0x50 => "Num 2", 0x51 => "Num 3", 0x52 => "Num 0", 0x53 => "Num .",
            0x56 => "\\ (ISO)", 0x57 => "F11", 0x58 => "F12",
            _    => $"Key {s:X2}",
        };
    }
}

internal static class MouseNames
{
    public static string FromId(ushort id) => id switch
    {
        1 => Services.Loc.T("S.Mouse.Left"),
        2 => Services.Loc.T("S.Mouse.Right"),
        3 => Services.Loc.T("S.Mouse.Middle"),
        4 => Services.Loc.T("S.Mouse.Button4"),
        5 => Services.Loc.T("S.Mouse.Button5"),
        _ => $"Mouse {id}",
    };
}
