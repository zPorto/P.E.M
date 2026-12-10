using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using CodKbmBridge.Mapping;
using CodKbmBridge.Models;

namespace CodKbmBridge.Services;

// Plays macros. Each running macro has its own thread and a high-resolution timer,
// so step times are kept to about a millisecond. Presses go through the mapper's
// overlay, which the 1 kHz output tick merges with the player's own input.
public sealed class MacroEngine
{
    private readonly InputMapper _mapper;
    private readonly Dictionary<string, CancellationTokenSource> _running = new(StringComparer.OrdinalIgnoreCase);

    public MacroEngine(InputMapper mapper) { _mapper = mapper; }

    public bool IsRunning(string name) { lock (_running) return _running.ContainsKey(name); }

    public IReadOnlyList<string> RunningNames() { lock (_running) return _running.Keys.ToList(); }

    public static bool ConditionMet(MacroCondition c, bool armed, bool firing, bool ads) => c switch
    {
        MacroCondition.Always      => armed,
        MacroCondition.ArmedOnly   => armed,
        MacroCondition.AdsOnly     => armed && ads,
        MacroCondition.WhileFiring => armed && firing,
        MacroCondition.NotFiring   => armed && !firing,
        _ => false,
    };

    public void Start(Macro macro, bool armed, bool firing, bool adsHeld)
    {
        if (!ConditionMet(macro.Condition, armed, firing, adsHeld))
        {
            DebugLog.Write("macro", $"'{macro.Name}' not started: condition {macro.Condition} not met");
            return;
        }
        lock (_running)
        {
            if (_running.ContainsKey(macro.Name)) return;
            var cts = new CancellationTokenSource();
            _running[macro.Name] = cts;
            var m = macro.Clone();
            new Thread(() => Run(m, cts)) { IsBackground = true, Name = "Macro " + m.Name, Priority = ThreadPriority.AboveNormal }.Start();
        }
        DebugLog.Write("macro", $"'{macro.Name}' started");
    }

    public void Stop(string macroName)
    {
        CancellationTokenSource? cts;
        lock (_running) _running.Remove(macroName, out cts);
        if (cts is null) return;
        cts.Cancel();
        DebugLog.Write("macro", $"'{macroName}' stopped");
    }

    public void StopAll()
    {
        lock (_running)
        {
            foreach (var cts in _running.Values) cts.Cancel();
            _running.Clear();
        }
        _mapper.ClearOverlay();
    }

    private void Run(Macro m, CancellationTokenSource cts)
    {
        var ct = cts.Token;
        var held = new Dictionary<MacroStep, InputMapper.OverlayToken?>();   // "until released" steps
        using var timer = new PrecisionTimer();
        var clock = Stopwatch.StartNew();
        try
        {
            int loops = m.LoopCount <= 0 ? int.MaxValue : m.LoopCount;
            var groups = MacroRules.Groups(m.Steps);
            bool anyTime = m.Steps.Any(s => s.DelayMs > 0 || !s.UntilReleased);
            for (int i = 0; i < loops && !ct.IsCancellationRequested; i++)
            {
                foreach (var g in groups)
                {
                    if (ct.IsCancellationRequested) break;
                    if (g[0].DelayMs > 0 && !Wait(g[0].DelayMs, timer, ct)) break;
                    RunGroup(g, held, timer, clock, ct);
                }
                // A repeating macro with no timed step would spin a core.
                if (!anyTime && loops == int.MaxValue) break;
            }
            // Keep "until released" steps held until the trigger stops the macro. A macro that
            // plays once per press has no release to wait for: they end with the last step.
            if (held.Count > 0 && !ct.IsCancellationRequested && m.Activation != MacroActivation.OncePerPress)
                ct.WaitHandle.WaitOne();
        }
        catch (Exception ex)
        {
            DebugLog.Write("error", $"macro '{m.Name}': {ex.Message}");
        }
        finally
        {
            foreach (var t in held.Values) _mapper.ReleaseOverlay(t);
            bool ranToEnd = false;
            lock (_running)
            {
                if (_running.TryGetValue(m.Name, out var cur) && cur == cts) { _running.Remove(m.Name); ranToEnd = true; }
            }
            if (ranToEnd) DebugLog.Write("macro", $"'{m.Name}' finished");
            // cts is not disposed here: Stop() may still be about to cancel it.
        }
    }

    private void RunGroup(List<MacroStep> group, Dictionary<MacroStep, InputMapper.OverlayToken?> held,
                          PrecisionTimer timer, Stopwatch clock, CancellationToken ct)
    {
        var timed = new List<(double ReleaseAt, InputMapper.OverlayToken? Token)>();
        double start = clock.Elapsed.TotalMilliseconds;
        try
        {
            foreach (var s in group)
            {
                if (s.Control == PadControl.None) continue;
                if (s.UntilReleased)
                {
                    if (!held.ContainsKey(s)) held[s] = _mapper.PressOverlay(s.Control, s.Percent);
                }
                else timed.Add((start + s.HoldMs, _mapper.PressOverlay(s.Control, s.Percent)));
            }
            timed.Sort((a, b) => a.ReleaseAt.CompareTo(b.ReleaseAt));
            while (timed.Count > 0)
            {
                double wait = timed[0].ReleaseAt - clock.Elapsed.TotalMilliseconds;
                if (wait > 0 && !Wait(wait, timer, ct)) return;
                _mapper.ReleaseOverlay(timed[0].Token);
                timed.RemoveAt(0);
            }
            // Groups with only timed steps already waited for the longest one; a group of
            // only "until released" steps takes no time.
        }
        finally
        {
            foreach (var t in timed) _mapper.ReleaseOverlay(t.Token);
        }
    }

    // Sleeps ms milliseconds; false when the macro was stopped meanwhile.
    private static bool Wait(double ms, PrecisionTimer timer, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        while (!ct.IsCancellationRequested)
        {
            double left = ms - sw.Elapsed.TotalMilliseconds;
            if (left <= 0) return true;
            if (left > 25) ct.WaitHandle.WaitOne(TimeSpan.FromMilliseconds(left - 20));
            else timer.Sleep(Math.Min(left, 5) / 1000.0);
        }
        return false;
    }
}
