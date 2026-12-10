using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using CodKbmBridge.Models;
using CodKbmBridge.Services;
using CodKbmBridge.Vigem;
using Nefarius.ViGEm.Client.Targets.Xbox360;

namespace CodKbmBridge.Mapping;

// Turns key/mouse events (input thread) into controller state (output thread, ~1 kHz).
// All state is guarded by one lock; events are raised after it is released.
public sealed class InputMapper
{
    private const double TapMs = 60;              // length of a Tap / quick-tap / wheel press
    private const int ControlCount = (int)PadControl.Macro4 + 1;

    private readonly object _gate = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private Profile _profile;
    private BindResolver _resolver;
    private MacroTriggers _macros = MacroTriggers.Empty;
    private int _pollingHz = 1000;

    private double _accX, _accY;
    private readonly VelocityWindow _window = new();
    private readonly HashSet<ushort> _keysDown = new();
    private readonly Dictionary<(InputKind, ushort), Press> _presses = new();
    private readonly Dictionary<(InputKind, ushort), Macro[]> _macroKeys = new();   // keys holding macros
    private readonly int[] _hold = new int[ControlCount];
    private readonly bool[] _toggled = new bool[ControlCount];
    private readonly double[] _pulseUntil = new double[ControlCount];
    private readonly bool[] _controllerTriggerOn = new bool[ControlCount];
    private readonly List<Rapid> _rapids = new();

    // Macro presses, merged with the player's own input on every output tick.
    private readonly int[] _overlay = new int[ControlCount];
    private double _ovLX, _ovLY, _ovRX, _ovRY;
    private readonly List<byte> _ovLT = new(), _ovRT = new();
    private int _overlayGeneration;

    private sealed class Press
    {
        public Bind? Normal, Long, Engaged;
        public double DownAt;
        public bool LongFired, Momentary;
        public bool Finished;     // a combo ended by releasing its other key; waits for its own key-up
        public InputTrigger? Trigger => (Normal ?? Long)?.Trigger;
    }
    private sealed record Rapid(PadControl Control, double Start, double Hz, Press Owner);

    // A macro step's press; released through ReleaseOverlay. Stale after ClearOverlay.
    public sealed record OverlayToken(PadControl Control, int Percent, int Generation);

    public event Action<Macro>? MacroPressed;
    public event Action<Macro>? MacroReleased;

    public InputMapper(Profile p)
    {
        _profile = p;
        _resolver = new BindResolver(p.Binds);
    }

    private double Now => _clock.Elapsed.TotalMilliseconds;

    public bool Ads  { get { lock (_gate) return IsActive(PadControl.LT, Now); } }
    public bool Fire { get { lock (_gate) return IsActive(PadControl.RT, Now); } }

    public void Rebind(Profile p)
    {
        var r = new BindResolver(p.Binds);
        lock (_gate) { _profile = p; _resolver = r; ResetLocked(); }
    }

    // Call on the UI thread after the active profile's binds were edited.
    public void ReloadBinds()
    {
        Profile p; lock (_gate) p = _profile;
        var r = new BindResolver(p.Binds);
        lock (_gate) { _resolver = r; ResetLocked(); }
    }

    public void SetMacros(IEnumerable<Macro> macros)
    {
        var t = new MacroTriggers(macros);
        lock (_gate) { _macros = t; _macroKeys.Clear(); Array.Clear(_controllerTriggerOn); }
    }

    public void SetPollingHz(int hz)
    {
        lock (_gate) _pollingHz = hz > 0 ? hz : 1000;
    }

    public void ResetState() { lock (_gate) ResetLocked(); }

    private void ResetLocked()
    {
        _accX = _accY = 0;
        _window.Clear();
        _keysDown.Clear();
        _presses.Clear();
        _macroKeys.Clear();
        Array.Clear(_hold);
        Array.Clear(_toggled);
        Array.Clear(_pulseUntil);
        Array.Clear(_controllerTriggerOn);
        _rapids.Clear();
    }

    // Returns true when the input belongs to P.E.M (a bind or a macro uses it);
    // false means nothing uses it, so it may go to Windows as normal input.
    public bool OnInput(InputKind kind, ushort code, bool down)
    {
        var events = new List<(Macro, bool)>();
        bool handled;
        lock (_gate)
        {
            handled = OnInputLocked(kind, code, down, events);
        }
        Raise(events);
        return handled;
    }

    private bool OnInputLocked(InputKind kind, ushort code, bool down, List<(Macro, bool)> ev)
    {
        var id = (kind, code);
        if (kind == InputKind.Key)
        {
            if (down) _keysDown.Add(code); else _keysDown.Remove(code);
        }

        bool handled = MacroKeyLocked(id, kind, code, down, ev);

        if (!down)
        {
            // Releasing any key of a key combination ends it, whichever key completed it.
            if (kind == InputKind.Key)
                foreach (var (otherId, other) in _presses)
                    if (!otherId.Equals(id) && other.Trigger is { IsCombo: true } t && t.Uses(code))
                    {
                        Release(other);
                        handled = true;
                    }
            if (!_presses.Remove(id, out var released)) return handled;
            Release(released);
            return true;
        }

        if (_presses.ContainsKey(id)) return true;   // key auto-repeat

        var (normal, longPress) = _resolver.Resolve(kind, code, _keysDown);
        if (normal is null && longPress is null) return handled;

        var press = new Press
        {
            Normal = normal,
            Long = longPress,
            DownAt = Now,
            Momentary = kind is InputKind.MouseWheelUp or InputKind.MouseWheelDown,
        };
        _presses[id] = press;
        if (longPress is null) Engage(press, normal!);
        if (DebugLog.Enabled)
            DebugLog.Write("bind", $"{new InputTrigger { Kind = kind, Code = code }.Describe()} -> {(normal ?? longPress)!.Control}" +
                                   (longPress is not null ? " (long press)" : ""));
        return true;
    }

    private bool MacroKeyLocked((InputKind, ushort) id, InputKind kind, ushort code, bool down, List<(Macro, bool)> ev)
    {
        if (!down)
        {
            bool any = false;
            if (kind == InputKind.Key)
                foreach (var otherId in _macroKeys.Keys.ToList())
                {
                    if (otherId.Equals(id)) continue;
                    var ended = _macroKeys[otherId].Where(m => m.Key.IsCombo && m.Key.Uses(code)).ToArray();
                    if (ended.Length == 0) continue;
                    foreach (var m in ended) ev.Add((m, false));
                    _macroKeys[otherId] = _macroKeys[otherId].Except(ended).ToArray();   // entry stays until its own key-up
                    any = true;
                }
            if (!_macroKeys.Remove(id, out var held)) return any;
            foreach (var m in held) ev.Add((m, false));
            return true;
        }
        if (_macroKeys.ContainsKey(id)) return true;      // auto-repeat of a held macro key
        var macros = _macros.ResolveKey(kind, code, _keysDown);
        if (macros.Length == 0) return false;
        _macroKeys[id] = macros;
        foreach (var m in macros) ev.Add((m, true));
        return true;
    }

    // The controller inputs a bind presses: its own and, if set, the one pressed together with it.
    private static IEnumerable<PadControl> Targets(Bind b)
    {
        if (PadControls.IsMacro(b.Control)) yield break;     // v0.1.2 macro keys are migrated on load
        yield return b.Control;
        if (b.AlsoPress != PadControl.None && b.AlsoPress != b.Control && !PadControls.IsMacro(b.AlsoPress))
            yield return b.AlsoPress;
    }

    private void Engage(Press p, Bind b)
    {
        foreach (var c in Targets(b))
        {
            switch (b.Mode)
            {
                case BindMode.Toggle:
                    _toggled[(int)c] = !_toggled[(int)c];
                    break;
                case BindMode.Tap:
                    Pulse(c);
                    break;
                case BindMode.RapidFire:
                case BindMode.Turbo:
                    if (p.Momentary) { Pulse(c); break; }
                    _rapids.Add(new Rapid(c, Now, Math.Clamp(b.RapidHz, 1, 30), p));
                    p.Engaged = b;
                    break;
                default:   // Hold, LongPress
                    if (p.Momentary) { Pulse(c); break; }
                    _hold[(int)c]++;
                    p.Engaged = b;
                    break;
            }
        }
    }

    private void Disengage(Press p)
    {
        var b = p.Engaged!;
        p.Engaged = null;
        if (b.Mode is BindMode.RapidFire or BindMode.Turbo)
        {
            _rapids.RemoveAll(r => r.Owner == p);
            return;
        }
        foreach (var c in Targets(b)) _hold[(int)c] = Math.Max(0, _hold[(int)c] - 1);
    }

    // Key released (or its combination ended): stop what it holds, or tap if a long press never fired.
    private void Release(Press p)
    {
        if (p.Finished) return;
        p.Finished = true;
        if (p.Engaged is not null) Disengage(p);
        else if (p.Long is not null && !p.LongFired && p.Normal is not null) QuickTap(p.Normal);
    }

    private void QuickTap(Bind b)
    {
        foreach (var c in Targets(b))
        {
            if (b.Mode == BindMode.Toggle) _toggled[(int)c] = !_toggled[(int)c];
            else Pulse(c);
        }
    }

    private void Pulse(PadControl c) => _pulseUntil[(int)c] = Now + TapMs;

    private void Raise(List<(Macro Macro, bool Down)> events)
    {
        foreach (var (m, down) in events)
        {
            if (down) MacroPressed?.Invoke(m);
            else      MacroReleased?.Invoke(m);
        }
    }

    // The player's own input (keys, mouse buttons), without macro presses.
    private bool IsUserActive(PadControl c, double now)
    {
        int i = (int)c;
        if (_hold[i] > 0 || _toggled[i] || _pulseUntil[i] > now) return true;
        foreach (var r in _rapids)
        {
            if (r.Control != c) continue;
            double phase = (now - r.Start) / 1000.0 * r.Hz;
            if (phase - Math.Floor(phase) < 0.5) return true;
        }
        return false;
    }

    private bool IsActive(PadControl c, double now) => _overlay[(int)c] > 0 || IsUserActive(c, now);

    public void AccumulateMouseDelta(int dx, int dy)
    {
        lock (_gate)
        {
            _accX += dx;
            _accY += dy;
            _window.Add(_clock.Elapsed.TotalSeconds, dx, dy);
        }
    }

    // ---- macro engine overlay -------------------------------------------------

    // Presses a controller input for a macro step. Percent sets stick push / trigger pressure.
    public OverlayToken? PressOverlay(PadControl c, int percent)
    {
        if (!MacroRules.IsStepControl(c)) return null;
        double f = Math.Clamp(percent, 1, 100) / 100.0;
        lock (_gate)
        {
            ApplyOverlayLocked(c, f, +1);
            return new OverlayToken(c, percent, _overlayGeneration);
        }
    }

    public void ReleaseOverlay(OverlayToken? t)
    {
        if (t is null) return;
        lock (_gate)
        {
            if (t.Generation != _overlayGeneration) return;   // already cleared by ClearOverlay
            ApplyOverlayLocked(t.Control, Math.Clamp(t.Percent, 1, 100) / 100.0, -1);
        }
    }

    private void ApplyOverlayLocked(PadControl c, double f, int sign)
    {
        switch (c)
        {
            case PadControl.LeftStickUp:     _ovLY += sign * f; break;
            case PadControl.LeftStickDown:   _ovLY -= sign * f; break;
            case PadControl.LeftStickLeft:   _ovLX -= sign * f; break;
            case PadControl.LeftStickRight:  _ovLX += sign * f; break;
            case PadControl.RightStickUp:    _ovRY += sign * f; break;
            case PadControl.RightStickDown:  _ovRY -= sign * f; break;
            case PadControl.RightStickLeft:  _ovRX -= sign * f; break;
            case PadControl.RightStickRight: _ovRX += sign * f; break;
            case PadControl.LT: case PadControl.RT:
            {
                var list = c == PadControl.LT ? _ovLT : _ovRT;
                byte level = (byte)Math.Round(f * 255);
                if (sign > 0) list.Add(level); else list.Remove(level);
                break;
            }
            default:
                _overlay[(int)c] = Math.Max(0, _overlay[(int)c] + sign);
                break;
        }
    }

    public void ClearOverlay()
    {
        lock (_gate)
        {
            Array.Clear(_overlay);
            _ovLX = _ovLY = _ovRX = _ovRY = 0;
            _ovLT.Clear();
            _ovRT.Clear();
            _overlayGeneration++;
        }
    }

    private static byte MaxLevel(List<byte> levels)
    {
        byte m = 0;
        foreach (var l in levels) if (l > m) m = l;
        return m;
    }

    // ---- output tick ------------------------------------------------------------
    public void ApplyToPad(PadBridge pad, double dtSeconds)
    {
        var events = new List<(Macro, bool)>();
        lock (_gate)
        {
            double now = Now;

            foreach (var p in _presses.Values)
            {
                if (p.Long is null || p.LongFired || p.Finished || p.Engaged is not null) continue;
                if (now - p.DownAt >= Math.Clamp(p.Long.LongPressMs, 100, 3000))
                {
                    p.LongFired = true;
                    Engage(p, p.Long);
                }
            }

            // Macros started by a controller input (e.g. RT): edges of the player's own input.
            foreach (var (control, macros) in _macros.ByControl)
            {
                bool on = IsUserActive(control, now);
                if (on == _controllerTriggerOn[(int)control]) continue;
                _controllerTriggerOn[(int)control] = on;
                foreach (var m in macros) events.Add((m, on));
            }

            var (lx, ly) = AimMath.Movement(
                IsActive(PadControl.LeftStickUp, now), IsActive(PadControl.LeftStickDown, now),
                IsActive(PadControl.LeftStickLeft, now), IsActive(PadControl.LeftStickRight, now), _profile);
            (lx, ly) = AimMath.ClampToCircle(lx + _ovLX, ly + _ovLY);
            pad.SetLeftStick(AimMath.ToAxis(lx), AimMath.ToAxis(ly));

            var (ax, ay) = _profile.SmoothingEnabled
                ? (_accX, _accY)
                : _window.Read(_clock.Elapsed.TotalSeconds, AimMath.RawWindowSeconds(_pollingHz));
            var (rx, ry) = AimMath.MouseToStick(ax, ay, _profile);
            var (kx, ky) = AimMath.Digital(
                IsActive(PadControl.RightStickUp, now), IsActive(PadControl.RightStickDown, now),
                IsActive(PadControl.RightStickLeft, now), IsActive(PadControl.RightStickRight, now));
            (rx, ry) = AimMath.ClampToCircle(rx + kx + _ovRX, ry + ky + _ovRY);
            pad.SetRightStick(AimMath.ToAxis(rx), AimMath.ToAxis(ry));

            pad.SetButton(Xbox360Button.A,             IsActive(PadControl.A, now));
            pad.SetButton(Xbox360Button.B,             IsActive(PadControl.B, now));
            pad.SetButton(Xbox360Button.X,             IsActive(PadControl.X, now));
            pad.SetButton(Xbox360Button.Y,             IsActive(PadControl.Y, now));
            pad.SetButton(Xbox360Button.LeftShoulder,  IsActive(PadControl.LB, now));
            pad.SetButton(Xbox360Button.RightShoulder, IsActive(PadControl.RB, now));
            pad.SetButton(Xbox360Button.LeftThumb,     IsActive(PadControl.LS, now));
            pad.SetButton(Xbox360Button.RightThumb,    IsActive(PadControl.RS, now));
            pad.SetButton(Xbox360Button.Up,            IsActive(PadControl.DPadUp, now));
            pad.SetButton(Xbox360Button.Down,          IsActive(PadControl.DPadDown, now));
            pad.SetButton(Xbox360Button.Left,          IsActive(PadControl.DPadLeft, now));
            pad.SetButton(Xbox360Button.Right,         IsActive(PadControl.DPadRight, now));
            pad.SetButton(Xbox360Button.Start,         IsActive(PadControl.Start, now));
            pad.SetButton(Xbox360Button.Back,          IsActive(PadControl.Back, now));

            pad.SetTrigger(true,  Math.Max(MaxLevel(_ovLT), IsActive(PadControl.LT, now) ? (byte)255 : (byte)0));
            pad.SetTrigger(false, Math.Max(MaxLevel(_ovRT), IsActive(PadControl.RT, now) ? (byte)255 : (byte)0));

            if (_profile.SmoothingEnabled)
            {
                double decay = Math.Exp(-Math.Max(0, dtSeconds) * Math.Clamp(_profile.AccumulatorDecayHz, 1, 200));
                _accX *= decay;
                _accY *= decay;
                // Under half a mouse count is no movement. Without this the decay never reaches
                // zero and the deadzone remap keeps the stick at DeadzoneMin after the mouse stops.
                if (Math.Abs(_accX) < 0.5) _accX = 0;
                if (Math.Abs(_accY) < 0.5) _accY = 0;
            }
            else
            {
                _accX = _accY = 0;    // turning smoothing back on starts from rest
            }
        }
        Raise(events);
    }
}
