using System;
using System.Collections.Generic;
using System.Linq;
using CodKbmBridge.Models;

namespace CodKbmBridge.Services;

// Immutable lookup from a key or controller input to the macros it starts.
// Built from a copy of the enabled macros, so the Macros page can edit freely.
public sealed class MacroTriggers
{
    public static readonly MacroTriggers Empty = new(Array.Empty<Macro>());

    private readonly Dictionary<(InputKind, ushort), Macro[]> _plain = new();
    private readonly Dictionary<ushort, Macro[]> _chords = new();
    public IReadOnlyDictionary<PadControl, Macro[]> ByControl { get; }

    public MacroTriggers(IEnumerable<Macro> macros)
    {
        var usable = macros.Where(m => m.Enabled && m.Steps.Count > 0).Select(m => m.Clone()).ToList();

        var keyed = usable.Where(m => m.Source == MacroSource.Key && !m.Key.IsEmpty).ToList();
        foreach (var g in keyed.Where(m => m.Key.Kind != InputKind.Chord).GroupBy(m => (m.Key.Kind, m.Key.Code)))
            _plain[g.Key] = g.ToArray();
        foreach (var g in keyed.Where(m => m.Key.Kind == InputKind.Chord)
                               .SelectMany(m => BindResolver.ChordKeys(m.Key).Select(k => (Key: k, Macro: m)))
                               .GroupBy(x => x.Key, x => x.Macro))
            _chords[g.Key] = g.ToArray();

        ByControl = usable
            .Where(m => m.Source == MacroSource.Controller && MacroRules.IsStepControl(m.Control))
            .GroupBy(m => m.Control)
            .ToDictionary(g => g.Key, g => g.ToArray());
    }

    // Macros started by this key: a held key combination wins over the plain key.
    public Macro[] ResolveKey(InputKind kind, ushort code, IReadOnlySet<ushort> keysDown)
    {
        if (kind == InputKind.Key && _chords.TryGetValue(code, out var chords))
        {
            var held = BindResolver.HeldChords(chords, m => m.Key, keysDown);
            if (held.Length > 0) return held;
        }
        return _plain.TryGetValue((kind, code), out var list) ? list : Array.Empty<Macro>();
    }
}
