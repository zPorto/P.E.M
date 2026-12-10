using System;
using System.Collections.Generic;
using System.Linq;

namespace CodKbmBridge.Models;

// Checks and repairs a macro loaded from a file, the JSON editor or an older version.
// Pure: no files, no UI, so it can be checked on its own.
public static class MacroRules
{
    public const int MaxSteps = 500;
    public const int MaxDelayMs = 60_000;
    public const int MaxHoldMs = 60_000;
    public const int MaxLoops = 10_000;
    public const int MaxNameLength = 60;

    public static void Normalize(Macro m)
    {
        m.Name = CleanName(m.Name);
        if (m.Description is { } d) m.Description = d.Length > 2000 ? d[..2000] : d;

        if (m.Trigger is MacroTriggerStyle legacy)
        {
            m.Activation = legacy == MacroTriggerStyle.Hold ? MacroActivation.WhileHeld : MacroActivation.Toggle;
            m.Trigger = null;
        }
        if (!Enum.IsDefined(m.Activation)) m.Activation = MacroActivation.WhileHeld;
        if (!Enum.IsDefined(m.Condition))  m.Condition = MacroCondition.Always;
        if (!Enum.IsDefined(m.Source))     m.Source = MacroSource.Key;

        m.Key ??= new InputTrigger();
        m.Key.Modifiers ??= new List<ushort>();
        if (!Enum.IsDefined(m.Key.Kind)) m.Key = new InputTrigger();
        if (!IsStepControl(m.Control)) m.Control = PadControl.None;

        m.LoopCount = Math.Clamp(m.LoopCount, 0, MaxLoops);

        m.Steps ??= new List<MacroStep>();
        m.Steps.RemoveAll(s => s is null);
        if (m.Steps.Count > MaxSteps) m.Steps.RemoveRange(MaxSteps, m.Steps.Count - MaxSteps);
        foreach (var s in m.Steps) NormalizeStep(s);
        if (m.Steps.Count > 0) m.Steps[0].WithPrevious = false;
    }

    public static void NormalizeStep(MacroStep s)
    {
        if (s.Control == PadControl.None && s.Action != PadAction.None)
            s.Control = PadControls.FromLegacy(s.Action);
        s.Action = PadAction.None;

        if (s.LeftTrigger is byte lt)
        {
            if (s.Control == PadControl.None) { s.Control = PadControl.LT; s.Percent = ByteToPercent(lt); }
            s.LeftTrigger = null;
        }
        if (s.RightTrigger is byte rt)
        {
            if (s.Control == PadControl.None) { s.Control = PadControl.RT; s.Percent = ByteToPercent(rt); }
            s.RightTrigger = null;
        }

        if (!IsStepControl(s.Control)) s.Control = PadControl.None;
        s.Percent = Math.Clamp(s.Percent, 1, 100);
        s.DelayMs = Math.Clamp(s.DelayMs, 0, MaxDelayMs);
        s.HoldMs  = Math.Clamp(s.HoldMs, 1, MaxHoldMs);
    }

    public static string CleanName(string? name)
    {
        var n = (name ?? "").Trim();
        foreach (var c in n) if (char.IsControl(c)) n = n.Replace(c.ToString(), "");
        if (n.Length > MaxNameLength) n = n[..MaxNameLength].Trim();
        return n.Length == 0 ? "Macro" : n;
    }

    // Controller inputs a macro step or a controller trigger may use.
    public static bool IsStepControl(PadControl c) =>
        c != PadControl.None && !PadControls.IsMacro(c) && Enum.IsDefined(c);

    public static bool UsesPercent(PadControl c) =>
        c is PadControl.LT or PadControl.RT ||
        PadControls.IsLeftStickDirection(c) || PadControls.IsRightStickDirection(c);

    private static int ByteToPercent(byte b) => Math.Clamp((int)Math.Round(b / 2.55), 1, 100);

    // Steps grouped by "starts together with the step above".
    public static List<List<MacroStep>> Groups(IReadOnlyList<MacroStep> steps)
    {
        var groups = new List<List<MacroStep>>();
        foreach (var s in steps)
        {
            if (groups.Count == 0 || !s.WithPrevious) groups.Add(new List<MacroStep>());
            groups[^1].Add(s);
        }
        return groups;
    }

    public sealed record TimelineBar(MacroStep Step, int Index, double StartMs, double EndMs, bool Open);

    // One play-through of the steps: when each step is pressed and released.
    // A step held "until released" stays pressed while the later steps run and ends
    // only when the macro stops (Open = true, EndMs = end of the play-through).
    // A group lasts as long as its longest timed step; the next group starts after it.
    public static (List<TimelineBar> Bars, double TotalMs) Timeline(IReadOnlyList<MacroStep> steps)
    {
        var timed = new List<(MacroStep S, int I, double Start, double End)>();
        var open = new List<(MacroStep S, int I, double Start)>();
        double t = 0;
        int index = 0;
        foreach (var g in Groups(steps))
        {
            t += g[0].DelayMs;
            double longest = 0;
            foreach (var s in g)
            {
                if (s.UntilReleased) open.Add((s, index++, t));
                else { timed.Add((s, index++, t, t + s.HoldMs)); longest = Math.Max(longest, s.HoldMs); }
            }
            t += longest;
        }
        var bars = timed.Select(b => new TimelineBar(b.S, b.I, b.Start, b.End, false))
                        .Concat(open.Select(b => new TimelineBar(b.S, b.I, b.Start, Math.Max(t, b.Start), true)))
                        .OrderBy(b => b.Index)
                        .ToList();
        return (bars, t);
    }

    // A macro with a step held "until released" keeps running after its last step
    // until its trigger stops it.
    public static bool HoldsUntilStopped(IReadOnlyList<MacroStep> steps) => steps.Any(s => s.UntilReleased);
}
