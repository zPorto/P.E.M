using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace CodKbmBridge.Services;

// One mouse as Interception numbers it, with the exact Windows device when MouseProbe
// identified it (null when it could not).
public sealed record MouseDevice(int Device, string Hwid, string? Instance);

public enum MouseMatch
{
    All,            // no mouse picked: every mouse aims
    Exact,          // the picked device itself
    OnlyOneOfType,  // the picked device is gone, but exactly one device of its type is there (e.g. receiver on another USB port)
    AllOfType,      // several devices of its type and none can be confirmed: all of them aim
    NotConnected,   // nothing of its type is connected: no mouse aims
}

// Which Interception device the saved choice points at now. Pure, so every case can be
// checked on its own; used both by the capture filter and by the mouse list.
public static class MouseSelection
{
    // The exact device when it is connected. Otherwise decided by its type (hardware id):
    // one device of that type is taken to be it (a receiver moved to another USB port gets a
    // new instance id); several are all used, because none can be confirmed; none = no aim.
    // A choice saved before devices could be told apart has no instance and is decided by type.
    public static (MouseMatch Match, int Device) Resolve(IReadOnlyList<MouseDevice> mice, string? hwid, string? instance)
    {
        if (string.IsNullOrEmpty(hwid)) return (MouseMatch.All, 0);
        if (!string.IsNullOrEmpty(instance) && mice.FirstOrDefault(m => Same(m.Instance, instance)) is { } hit)
            return (MouseMatch.Exact, hit.Device);
        var sameType = mice.Where(m => Same(m.Hwid, hwid)).ToList();
        return sameType.Count switch
        {
            1 => (MouseMatch.OnlyOneOfType, sameType[0].Device),
            0 => (MouseMatch.NotConnected, 0),
            _ => (MouseMatch.AllOfType, 0),
        };
    }

    // The probe's answer is only trusted when it names a device of the same vendor and product.
    public static bool Consistent(string hwid, string? instance)
    {
        if (string.IsNullOrEmpty(instance)) return false;
        string? Key(string s)
        {
            var m = Regex.Match(s, @"VID_([0-9A-F]{4}).*?PID_([0-9A-F]{4})", RegexOptions.IgnoreCase);
            return m.Success ? (m.Groups[1].Value + ":" + m.Groups[2].Value).ToUpperInvariant() : null;
        }
        var a = Key(hwid);
        return a is not null && a == Key(instance);
    }

    private static bool Same(string? a, string? b) =>
        a is not null && b is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
