using System.Collections.Generic;
using System.Linq;
using CodKbmBridge.Models;
using CodKbmBridge.Services;

namespace CodKbmBridge.ViewModels;

// Translated names and descriptions of controller inputs.
public static class ControlText
{
    private static readonly HashSet<PadControl> BrandSpecific = new()
    {
        PadControl.A, PadControl.B, PadControl.X, PadControl.Y,
        PadControl.LB, PadControl.RB, PadControl.LT, PadControl.RT,
        PadControl.LS, PadControl.RS, PadControl.Start, PadControl.Back,
    };

    public static string Name(PadControl c, PadBrand brand) =>
        Loc.T(brand == PadBrand.PlayStation && BrandSpecific.Contains(c) ? $"S.Ctl.PS.{c}" : $"S.Ctl.{c}");

    // What the input does in Call of Duty with the Default button layout ("" if none).
    public static string Role(PadControl c)
    {
        var key = $"S.Role.{c}";
        var s = Loc.T(key);
        return s == key ? "" : s;
    }

    public static IEnumerable<Bind> Ordered(Profile p, PadControl c) =>
        p.Binds.Where(b => b.Control == c).OrderBy(b => b.Rank);

    public static string Keys(Profile p, PadControl c)
    {
        var keys = Ordered(p, c).Where(b => b.Enabled && !b.Trigger.IsEmpty).Select(Describe).ToList();
        return keys.Count == 0 ? Loc.T("S.Binds.Unbound") : string.Join("   ·   ", keys);
    }

    // "Space", "F (long press)", ...
    public static string Describe(Bind b)
    {
        var t = b.Trigger.Describe();
        return b.Mode switch
        {
            BindMode.LongPress => $"{t} ({Loc.T("S.Mode.Short.LongPress")})",
            BindMode.Toggle    => $"{t} ({Loc.T("S.Mode.Short.Toggle")})",
            BindMode.Tap       => $"{t} ({Loc.T("S.Mode.Short.Tap")})",
            BindMode.RapidFire or BindMode.Turbo => $"{t} ({Loc.T("S.Mode.Short.RapidFire")})",
            _ => t,
        };
    }

    // Groups opened together by one click on the controller picture.
    public static PadControl[] Group(string key) => key switch
    {
        "LeftStick"  => new[] { PadControl.LeftStickUp, PadControl.LeftStickDown, PadControl.LeftStickLeft, PadControl.LeftStickRight, PadControl.LS },
        "RightStick" => new[] { PadControl.RS, PadControl.RightStickUp, PadControl.RightStickDown, PadControl.RightStickLeft, PadControl.RightStickRight },
        _ => System.Enum.TryParse<PadControl>(key, out var c) ? new[] { c } : System.Array.Empty<PadControl>(),
    };

    public static string GroupTitle(string key, PadBrand brand) => key switch
    {
        "LeftStick"  => Loc.T("S.Ctl.LeftStick"),
        "RightStick" => Loc.T("S.Ctl.RightStick"),
        _ => System.Enum.TryParse<PadControl>(key, out var c) ? Name(c, brand) : key,
    };
}
