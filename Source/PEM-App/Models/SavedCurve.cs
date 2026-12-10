using System;
using System.Collections.Generic;
using System.Linq;

namespace CodKbmBridge.Models;

// A response curve kept by name in config.json, shared by every profile.
public sealed class SavedCurve
{
    public string Name { get; set; } = "";
    public List<CurvePoint> Points { get; set; } = new();

    public const int MaxCount = 100;
    public const int MaxPoints = 200;
    public const int MaxNameLength = 60;

    // A usable curve: the same rules the response curve itself follows (Curve.IsValid),
    // and a bounded size so a hand-edited file cannot grow without limit.
    public bool IsUsable =>
        !string.IsNullOrWhiteSpace(Name) &&
        Points is { Count: >= 2 and <= MaxPoints } &&
        new Curve { Points = Points }.IsValid;

    // Drops unusable entries and repeated names (the first one wins), trims names,
    // sorts and clamps points, and keeps at most MaxCount curves.
    public static List<SavedCurve> Clean(List<SavedCurve>? list)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<SavedCurve>();
        foreach (var c in list ?? new List<SavedCurve>())
        {
            if (c is null) continue;
            c.Name = (c.Name ?? "").Trim();
            if (c.Name.Length > MaxNameLength) c.Name = c.Name[..MaxNameLength];
            if (!c.IsUsable || !seen.Add(c.Name)) continue;
            var curve = new Curve { Points = Curve.Copy(c.Points) };
            curve.SortAndClamp();
            c.Points = curve.Points;
            result.Add(c);
            if (result.Count == MaxCount) break;
        }
        return result;
    }
}
