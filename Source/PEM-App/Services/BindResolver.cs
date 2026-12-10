using System;
using System.Collections.Generic;
using System.Linq;
using CodKbmBridge.Models;

namespace CodKbmBridge.Services;

// Immutable lookup from a physical input to the binds it can fire. Built from a
// copy of the profile's binds, so the UI can edit the profile while the input
// thread resolves keys. Priority: chord before plain key, then Rank (position in
// the controller input's key list), then the fixed controller order.
public sealed class BindResolver
{
    private readonly Dictionary<(InputKind, ushort), Bind[]> _plain = new();
    private readonly Dictionary<ushort, Bind[]> _chords = new();

    public BindResolver(IEnumerable<Bind> binds)
    {
        var usable = binds
            .Where(b => b.Enabled && b.Control != PadControl.None && !b.Trigger.IsEmpty)
            .Select(b => b.Clone())
            .OrderBy(Priority)
            .ToList();

        foreach (var g in usable.Where(b => b.Trigger.Kind != InputKind.Chord)
                                .GroupBy(b => (b.Trigger.Kind, b.Trigger.Code)))
            _plain[g.Key] = g.ToArray();

        foreach (var g in usable.Where(b => b.Trigger.Kind == InputKind.Chord)
                                .GroupBy(b => b.Trigger.Code))
            _chords[g.Key] = g.ToArray();
    }

    public static (int Rank, int Order) Priority(Bind b) =>
        (b.Rank, Array.IndexOf(PadControls.All, b.Control));

    // Best normal bind and best long-press bind for this input.
    public (Bind? Normal, Bind? LongPress) Resolve(InputKind kind, ushort code, IReadOnlySet<ushort> keysDown)
    {
        Bind[]? list = null;
        if (kind == InputKind.Key && _chords.TryGetValue(code, out var chords))
        {
            var held = chords.Where(c => c.Trigger.Modifiers.Count > 0 && c.Trigger.Modifiers.All(keysDown.Contains)).ToArray();
            if (held.Length > 0) list = held;
        }
        if (list is null && !_plain.TryGetValue((kind, code), out list)) return (null, null);

        Bind? normal = null, longPress = null;
        foreach (var b in list)
        {
            if (b.Mode == BindMode.LongPress) longPress ??= b;
            else normal ??= b;
        }
        return (normal, longPress);
    }

    // For the UI: binds that lose to another bind on the same key, with the winner.
    // A normal bind and a long-press bind on one key do not conflict (tap vs hold).
    public static Dictionary<Bind, Bind> Losers(IEnumerable<Bind> binds)
    {
        var result = new Dictionary<Bind, Bind>();
        var groups = binds
            .Where(b => b.Enabled && b.Control != PadControl.None && !b.Trigger.IsEmpty)
            .GroupBy(b => (b.Trigger.Kind, b.Trigger.Code,
                           string.Join(",", b.Trigger.Modifiers.OrderBy(m => m)),
                           b.Mode == BindMode.LongPress));
        foreach (var g in groups)
        {
            var ordered = g.OrderBy(Priority).ToList();
            for (int i = 1; i < ordered.Count; i++) result[ordered[i]] = ordered[0];
        }
        return result;
    }
}
