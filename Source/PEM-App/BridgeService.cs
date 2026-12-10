using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using CodKbmBridge.Interception;
using CodKbmBridge.Mapping;
using CodKbmBridge.Models;
using CodKbmBridge.Services;
using CodKbmBridge.Vigem;
using static CodKbmBridge.Interception.InterceptionNative;

namespace CodKbmBridge;

// Owns the drivers. "Active" = virtual controller connected and keyboard / mouse captured
// (the toggle key works); "Armed" = keys and mouse drive the controller.
public sealed class BridgeService : IDisposable
{
    private readonly AppConfig _cfg;
    private readonly InputMapper _mapper;
    private readonly PadBridge _pad = new();
    private readonly MacroEngine _macros;
    private readonly ForegroundWatcher _fg;
    private readonly PollingMeter _meter = new();
    private InterceptionContext? _ctx;

    private Thread? _inputThread;
    private Thread? _outputThread;
    private volatile bool _run;
    private volatile bool _armed;
    private volatile bool _active;
    private volatile bool _detecting;
    private readonly object _life = new();
    private readonly object _armGate = new();

    // Keys and mouse buttons Windows saw go down; their release always reaches Windows.
    private readonly HashSet<ushort> _keysInWindows = new();
    private ushort _mouseButtonsInWindows;

    // Movement seen per Interception device (input thread writes, UI reads).
    private readonly long[] _moveTotal = new long[INTERCEPTION_MAX_DEVICE + 1];
    private readonly double[] _moveLast = new double[INTERCEPTION_MAX_DEVICE + 1];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private volatile int _exactMouseDevice;

    public event Action<bool>? ArmedChanged;
    public event Action<bool>? ActiveChanged;
    public event Action<Profile>? ProfileChanged;
    public event Action<(InputKind Kind, ushort Code, bool Down)>? InputObserved;

    public bool Armed => _armed;
    public bool Active => _active;
    public AppConfig Config => _cfg;
    public Profile ActiveProfile => _cfg.ActiveProfile;
    public MacroEngine Macros => _macros;

    public BridgeService(AppConfig cfg)
    {
        _cfg = cfg;
        _mapper = new InputMapper(_cfg.ActiveProfile);
        _macros = new MacroEngine(_mapper);
        _fg = new ForegroundWatcher();
        _fg.ForegroundChanged += exe => App.UiInvoke(() => OnForegroundChanged(exe));

        _mapper.MacroPressed  += OnMacroPressed;
        _mapper.MacroReleased += OnMacroReleased;
    }

    // ---- on / off ---------------------------------------------------------------

    // Connects the virtual controller and starts capturing. Throws when a driver is missing.
    public void Activate()
    {
        lock (_life)
        {
            if (_active) return;
            try
            {
                _pad.Connect();
                _ctx = new InterceptionContext();
                ApplyFilters();
            }
            catch
            {
                try { _ctx?.Dispose(); } catch { }
                _ctx = null;
                try { _pad.Dispose(); } catch { }
                throw;
            }
            _meter.Reset();
            _run = true;
            _inputThread  = new Thread(InputLoop)  { IsBackground = true, Name = "Interception-Input", Priority = ThreadPriority.Highest };
            _outputThread = new Thread(OutputLoop) { IsBackground = true, Name = "ViGEm-Output",       Priority = ThreadPriority.Highest };
            _inputThread.Start();
            _outputThread.Start();
            _active = true;
        }
        DebugLog.Write("app", "P.E.M turned on: virtual controller connected, keyboard and mouse captured");
        ActiveChanged?.Invoke(true);
    }

    // Releases everything: controller unplugged, keyboard and mouse back to normal.
    public void Deactivate()
    {
        lock (_life)
        {
            if (!_active) return;
            SetArmed(false);
            _run = false;
            try { _inputThread?.Join(500);  } catch { }
            try { _outputThread?.Join(500); } catch { }
            _inputThread = _outputThread = null;
            try { _macros.StopAll(); } catch { }
            _mapper.ResetState();
            try { _ctx?.Dispose(); } catch { }
            _ctx = null;
            try { _pad.Dispose(); } catch { }
            lock (_keysInWindows) _keysInWindows.Clear();
            _mouseButtonsInWindows = 0;
            _detecting = false;
            _active = false;
        }
        DebugLog.Write("app", "P.E.M turned off: virtual controller removed, keyboard and mouse released");
        ActiveChanged?.Invoke(false);
    }

    public void Stop() => Deactivate();

    public void Dispose()
    {
        Deactivate();
        try { _fg.Dispose(); } catch { }
    }

    // ---- mouse ------------------------------------------------------------------

    // Every mouse Interception sees, each with the exact Windows device it is (MouseProbe).
    // Works while P.E.M is off through a short-lived context.
    public List<MouseDevice> ListMice()
    {
        if (_ctx is { } ctx) return Probe(ctx);
        try
        {
            using var temp = new InterceptionContext();
            return Probe(temp);
        }
        catch (Exception ex)
        {
            DebugLog.Write("mouse", "cannot list mice: " + ex.Message);
            return new();
        }
    }

    private static List<MouseDevice> Probe(InterceptionContext ctx)
    {
        var mice = ctx.EnumerateMice().Where(m => m.Hwid.Length > 0).ToList();
        var found = MouseProbe.Identify(mice.Select(m => m.Device).ToList(), ctx.SendEmptyMouse);
        var list = mice.Select(m => new MouseDevice(m.Device, m.Hwid,
            found.TryGetValue(m.Device, out var inst) && MouseSelection.Consistent(m.Hwid, inst) ? inst : null)).ToList();
        foreach (var m in list)
            DebugLog.Write("mouse", $"#{m.Device} {m.Hwid} = {m.Instance ?? "not identified"}");
        return list;
    }

    // hwid null = every mouse drives the aim.
    public void SelectMouse(MouseDevice? mouse, string? name)
    {
        _cfg.SelectedMouseHwid = mouse?.Hwid;
        _cfg.SelectedMouseInstance = mouse?.Instance;
        _cfg.SelectedMouseName = mouse is null ? null : name;
        _cfg.SelectedMouseDevice = mouse?.Device ?? 0;
        _cfg.Save();
        ApplyFilters();
        _meter.Reset();
        DebugLog.Write("mouse", mouse is null ? "aim from every mouse"
                                              : $"aim from #{mouse.Device} {name} ({mouse.Instance ?? mouse.Hwid})");
    }

    // How the saved mouse was found the last time the capture was set up.
    public MouseMatch MouseMatch { get; private set; } = MouseMatch.All;

    private void ApplyFilters()
    {
        if (_ctx is null) return;
        if (_detecting) { _ctx.SetFilters(null, 0); _exactMouseDevice = 0; return; }

        // Interception numbers can change after a restart or a replug: find the saved device again.
        int device = 0;
        if (_cfg.SelectedMouseHwid is not null)
        {
            var mice = Probe(_ctx);
            var (match, dev) = MouseSelection.Resolve(mice, _cfg.SelectedMouseHwid, _cfg.SelectedMouseInstance);
            MouseMatch = match;
            device = dev;
            // The only device of its type: remember it as the exact one from now on.
            if (match == MouseMatch.OnlyOneOfType && mice.First(m => m.Device == dev).Instance is { } inst)
            {
                _cfg.SelectedMouseInstance = inst;
                MouseMatch = MouseMatch.Exact;
            }
            if (dev != 0 && dev != _cfg.SelectedMouseDevice) _cfg.SelectedMouseDevice = dev;
            _cfg.Save();
            DebugLog.Write("mouse", $"saved mouse: {match}, device #{dev}");
        }
        else MouseMatch = MouseMatch.All;
        _exactMouseDevice = _ctx.SetFilters(_cfg.SelectedMouseHwid, device);
    }

    // While detecting, every mouse is read and passed to Windows untouched so
    // MouseActivity shows which one the player is moving.
    public bool Detecting
    {
        get => _detecting;
        set
        {
            lock (_life)
            {
                if (_detecting == value) return;
                _detecting = value;
                ApplyFilters();
            }
        }
    }

    public (long Total, double SecondsAgo) MouseActivity(int device)
    {
        if (device < 0 || device > INTERCEPTION_MAX_DEVICE) return (0, double.PositiveInfinity);
        long total = Interlocked.Read(ref _moveTotal[device]);
        double last = Volatile.Read(ref _moveLast[device]);
        return (total, total == 0 ? double.PositiveInfinity : _clock.Elapsed.TotalSeconds - last);
    }

    // Device that is actually filtered for aiming (0 = by hardware id or all mice).
    public int ExactMouseDevice => _exactMouseDevice;

    public int MeasuredPollingHz => _meter.Hz;
    public int EffectivePollingHz => _cfg.MousePollingHz > 0 ? _cfg.MousePollingHz : (_meter.Hz > 0 ? _meter.Hz : 1000);
    public int EffectiveOutputHz => _cfg.OutputRateHz > 0
        ? Math.Clamp(_cfg.OutputRateHz, 60, 2000)
        : Math.Clamp(EffectivePollingHz, 250, 1000);

    public Xbox360Report SnapshotPad() => _pad.Snapshot();

    // ---- profiles, binds, macros -------------------------------------------------

    // Automatic switching by program: a profile picked by hand stays active while the player
    // goes back to the game that was in front when it was picked (Alt+Tab to P.E.M and back).
    // Another game with its own profile coming to the front switches again.
    private string? _lastGameExe;        // last program in front that a profile switches for
    private bool _handPicked;
    private string? _handPickedGame;     // null = the next game that comes to the front

    // A profile chosen by the player (Profiles page, tray, new, import, delete).
    public void SwitchProfile(string name)
    {
        if (!_cfg.Profiles.Any(x => x.Name == name)) return;
        _handPicked = true;
        _handPickedGame = _lastGameExe;
        ApplyProfile(name);
    }

    private void ApplyProfile(string name)
    {
        var p = _cfg.Profiles.FirstOrDefault(x => x.Name == name);
        if (p is null) return;
        _macros.StopAll();
        _cfg.ActiveProfileName = name;
        _cfg.Save();
        _mapper.Rebind(p);
        DebugLog.Write("profile", $"switched to '{name}'");
        ProfileChanged?.Invoke(p);
    }

    // Call after the active profile's key lists were edited (UI thread).
    public void ReloadBinds()
    {
        _macros.StopAll();
        _mapper.ReloadBinds();
    }

    // Call after the whole config was replaced (JSON editor).
    public void ReloadConfig()
    {
        _macros.StopAll();
        _mapper.Rebind(_cfg.ActiveProfile);
        lock (_life) ApplyFilters();
        _meter.Reset();
        ProfileChanged?.Invoke(_cfg.ActiveProfile);
    }

    public void SetMacros(IEnumerable<Macro> macros)
    {
        _macros.StopAll();
        _mapper.SetMacros(macros);
    }

    // ---- arming -------------------------------------------------------------------

    public void SetArmed(bool armed)
    {
        lock (_armGate)
        {
            if (armed == _armed) return;
            if (armed && !_active) return;
            ToggleArmedLocked();
        }
    }

    private void OnForegroundChanged(string exe)
    {
        var match = _cfg.Profiles.FirstOrDefault(p =>
            !string.IsNullOrEmpty(p.AutoSwitchExe) &&
            string.Equals(p.AutoSwitchExe, exe, StringComparison.OrdinalIgnoreCase));
        if (match is null) return;
        _lastGameExe = exe;
        if (_handPicked)
        {
            _handPickedGame ??= exe;
            if (string.Equals(_handPickedGame, exe, StringComparison.OrdinalIgnoreCase)) return;
            _handPicked = false;
        }
        if (match.Name != _cfg.ActiveProfileName)
        {
            DebugLog.Write("profile", $"{exe} came to the front");
            ApplyProfile(match.Name);
        }
    }

    private void OnMacroPressed(Macro m)
    {
        switch (m.Activation)
        {
            case MacroActivation.Toggle when _macros.IsRunning(m.Name):
                _macros.Stop(m.Name);
                break;
            case MacroActivation.OncePerPress when m.LoopCount == 0 && _macros.IsRunning(m.Name):
                _macros.Stop(m.Name);          // a forever-repeating one stops on the next press
                break;
            default:
                if (!_macros.IsRunning(m.Name)) _macros.Start(m, _armed, _mapper.Fire, _mapper.Ads);
                break;
        }
    }

    private void OnMacroReleased(Macro m)
    {
        if (m.Activation == MacroActivation.WhileHeld) _macros.Stop(m.Name);
    }

    private void ToggleArmed()
    {
        lock (_armGate) ToggleArmedLocked();
    }

    private void ToggleArmedLocked()
    {
        _armed = !_armed;
        if (!_armed)
        {
            _macros.StopAll();
            _mapper.ResetState();
            _pad.Neutralize();
        }
        DebugLog.Write("app", _armed ? "ARMED: keyboard and mouse now drive the controller" : "DISARMED: keyboard and mouse back to normal");
        ArmedChanged?.Invoke(_armed);
    }

    // ---- input thread -------------------------------------------------------------

    private void InputLoop()
    {
        var ctx = _ctx;
        if (ctx is null) return;

        var stroke = new Stroke();
        double statsAt = _clock.Elapsed.TotalSeconds;
        int reports = 0, statsDevice = 0;
        long sumX = 0, sumY = 0;

        while (_run)
        {
            int device = ctx.Wait(50);
            if (device > 0 && ctx.Receive(device, ref stroke) > 0)
            {
                try
                {
                    if (ctx.IsKeyboard(device)) OnKeyboard(ctx, device, ref stroke);
                    else if (ctx.IsMouse(device))
                    {
                        if (OnMouse(ctx, device, ref stroke) is var (dx, dy) && (dx != 0 || dy != 0))
                        {
                            reports++; sumX += dx; sumY += dy; statsDevice = device;
                        }
                    }
                    else ctx.Send(device, ref stroke);
                }
                catch (Exception ex)
                {
                    DebugLog.Write("error", "input: " + ex.Message);
                }
            }

            double now = _clock.Elapsed.TotalSeconds;
            if (now - statsAt >= 1.0)
            {
                if (DebugLog.Enabled && reports > 0)
                    DebugLog.Write("mouse", $"#{statsDevice}: {reports} reports in {now - statsAt:0.0} s, moved x {sumX:+0;-0;0} y {sumY:+0;-0;0}, measured {_meter.Hz} Hz");
                statsAt = now; reports = 0; sumX = sumY = 0;
            }
        }
    }

    private void OnKeyboard(InterceptionContext ctx, int device, ref Stroke stroke)
    {
        bool extended = (stroke.key.state & KEY_E0) != 0;
        bool down     = (stroke.key.state & KEY_UP) == 0;
        ushort code   = (ushort)(stroke.key.code | (extended ? KeyNames.Extended : 0));

        // Toggle (arm/disarm) key is global, swallowed in both states.
        if (stroke.key.code == _cfg.ToggleScanCode && extended == _cfg.ToggleIsExtended)
        {
            if (down) ToggleArmed();
            return;
        }

        if (!_armed)
        {
            SendKey(ctx, device, ref stroke, code, down);
            return;
        }

        bool handled = _mapper.OnInput(InputKind.Key, code, down);
        bool send;
        lock (_keysInWindows)
            send = down ? !handled && _cfg.PassUnboundKeys : _keysInWindows.Contains(code);
        if (send) SendKey(ctx, device, ref stroke, code, down);
        if (DebugLog.Enabled)
            DebugLog.Write("key", $"{KeyNames.FromScan(code)} {(down ? "down" : "up")}" +
                                  (handled ? "" : send ? " (not bound: sent to Windows)" : " (not bound: blocked)"));
        InputObserved?.Invoke((InputKind.Key, code, down));
    }

    private void SendKey(InterceptionContext ctx, int device, ref Stroke stroke, ushort code, bool down)
    {
        ctx.Send(device, ref stroke);
        lock (_keysInWindows)
        {
            if (down) _keysInWindows.Add(code); else _keysInWindows.Remove(code);
        }
    }

    private static readonly (ushort Down, ushort Up, ushort Id)[] MouseButtons =
    {
        (MOUSE_LEFT_DOWN, MOUSE_LEFT_UP, 1), (MOUSE_RIGHT_DOWN, MOUSE_RIGHT_UP, 2),
        (MOUSE_MIDDLE_DOWN, MOUSE_MIDDLE_UP, 3), (MOUSE_BUTTON_4_DOWN, MOUSE_BUTTON_4_UP, 4),
        (MOUSE_BUTTON_5_DOWN, MOUSE_BUTTON_5_UP, 5),
    };

    // Returns the relative movement of the stroke (0, 0 if none).
    private (int Dx, int Dy) OnMouse(InterceptionContext ctx, int device, ref Stroke stroke)
    {
        ushort s = stroke.mouse.state;
        bool relative = (stroke.mouse.flags & MOUSE_MOVE_ABSOLUTE) == 0;
        int dx = relative ? stroke.mouse.x : 0, dy = relative ? stroke.mouse.y : 0;
        if (dx != 0 || dy != 0)
        {
            double now = _clock.Elapsed.TotalSeconds;
            Interlocked.Add(ref _moveTotal[device], Math.Abs((long)dx) + Math.Abs((long)dy));
            Volatile.Write(ref _moveLast[device], now);
            if (!_detecting) _meter.Report(now);
        }

        if (!_armed || _detecting)
        {
            ctx.Send(device, ref stroke);
            foreach (var (down, up, id) in MouseButtons)
            {
                if ((s & down) != 0) _mouseButtonsInWindows |= (ushort)(1 << id);
                if ((s & up) != 0)   _mouseButtonsInWindows &= (ushort)~(1 << id);
            }
            return (dx, dy);
        }

        ushort pass = 0;
        foreach (var (down, up, id) in MouseButtons)
        {
            if ((s & down) != 0)
            {
                bool handled = _mapper.OnInput(InputKind.MouseButton, id, true);
                if (!handled && _cfg.PassUnboundKeys) { pass |= down; _mouseButtonsInWindows |= (ushort)(1 << id); }
                InputObserved?.Invoke((InputKind.MouseButton, id, true));
                if (DebugLog.Enabled) DebugLog.Write("mouse", $"{MouseNames.FromId(id)} down" + (handled ? "" : pass != 0 ? " (not bound: sent to Windows)" : " (not bound: blocked)"));
            }
            if ((s & up) != 0)
            {
                _mapper.OnInput(InputKind.MouseButton, id, false);
                if ((_mouseButtonsInWindows & (1 << id)) != 0) { pass |= up; _mouseButtonsInWindows &= (ushort)~(1 << id); }
                InputObserved?.Invoke((InputKind.MouseButton, id, false));
            }
        }

        if ((s & MOUSE_WHEEL) != 0 && stroke.mouse.rolling != 0)
        {
            var kind = stroke.mouse.rolling > 0 ? InputKind.MouseWheelUp : InputKind.MouseWheelDown;
            bool handled = _mapper.OnInput(kind, 0, true);
            _mapper.OnInput(kind, 0, false);
            if (!handled && _cfg.PassUnboundKeys) pass |= MOUSE_WHEEL;
            InputObserved?.Invoke((kind, 0, true));
        }

        if (dx != 0 || dy != 0) _mapper.AccumulateMouseDelta(dx, dy);

        if (pass != 0)
        {
            // Buttons / wheel only: the movement stays with the aim.
            var copy = stroke;
            copy.mouse.state = pass;
            copy.mouse.flags = 0;
            copy.mouse.x = copy.mouse.y = 0;
            if ((pass & MOUSE_WHEEL) == 0) copy.mouse.rolling = 0;
            ctx.Send(device, ref copy);
        }
        return (dx, dy);
    }

    // ---- output thread ------------------------------------------------------------

    private void OutputLoop()
    {
        using var timer = new PrecisionTimer();
        var sw = Stopwatch.StartNew();
        int rate = EffectiveOutputHz;
        double period = 1.0 / rate;
        double next = sw.Elapsed.TotalSeconds + period;
        double last = sw.Elapsed.TotalSeconds;
        double statsAt = last, worstLate = 0;
        int ticks = 0;
        _mapper.SetPollingHz(EffectivePollingHz);

        while (_run)
        {
            double now = sw.Elapsed.TotalSeconds;
            if (now - statsAt >= 1.0)
            {
                if (DebugLog.Enabled && _armed)
                {
                    var r = _pad.Snapshot();
                    DebugLog.Write("output", $"{ticks} controller updates in {now - statsAt:0.0} s (target {rate}/s), worst delay {worstLate * 1000:0.00} ms, " +
                                             $"right stick {r.RightStickX},{r.RightStickY}  left stick {r.LeftStickX},{r.LeftStickY}");
                }
                statsAt = now; ticks = 0; worstLate = 0;
                int newRate = EffectiveOutputHz;
                if (newRate != rate)
                {
                    DebugLog.Write("output", $"update rate {rate} -> {newRate} per second");
                    rate = newRate;
                    period = 1.0 / rate;
                }
                _mapper.SetPollingHz(EffectivePollingHz);
            }

            if (!_armed)
            {
                // Nothing to send while disarmed; check again shortly.
                timer.Sleep(0.02);
                last = sw.Elapsed.TotalSeconds;
                next = last + period;
                continue;
            }

            double dt = now - last;
            last = now;
            worstLate = Math.Max(worstLate, now - (next - period));

            _mapper.ApplyToPad(_pad, dt);
            try { _pad.Submit(); } catch (Exception ex) { DebugLog.Write("error", "controller update: " + ex.Message); }
            ticks++;

            next += period;
            double sleep = next - sw.Elapsed.TotalSeconds;
            if (sleep > 0) timer.Sleep(sleep);
            else if (sleep < -0.010) next = sw.Elapsed.TotalSeconds + period;
        }

        try { _pad.Neutralize(); } catch { }
    }
}
