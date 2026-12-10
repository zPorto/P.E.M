using System;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;

namespace CodKbmBridge.Vigem;

// Snapshot-and-submit wrapper around a ViGEm Xbox 360 target.
// All public setters are lock-protected; Submit copies the snapshot under the
// same lock and writes it to the pad with AutoSubmitReport off.
public sealed class PadBridge : IDisposable
{
    private ViGEmClient? _client;
    private IXbox360Controller? _pad;
    private readonly object _gate = new();
    private Xbox360Report _state;

    // Buttons the UI / BindResolver has touched since Connect — used so Submit only
    // writes buttons that were set at least once, letting us avoid clobbering any
    // button the user never bound.
    private ushort _knownButtons;

    public event Action<(byte Large, byte Small)>? OnRumble;

    public void Connect()
    {
        _client = new ViGEmClient();
        _pad = _client.CreateXbox360Controller();
        _pad.AutoSubmitReport = false;
        _pad.FeedbackReceived += (_, e) =>
            OnRumble?.Invoke((e.LargeMotor, e.SmallMotor));
        _pad.Connect();
        // A new pad reports random stick values through XInput until a report that differs
        // from the driver's own (all zero) arrives; a zero report alone is dropped as a duplicate.
        _pad.LeftThumbX = 1;
        _pad.SubmitReport();
        _pad.LeftThumbX = 0;
        _pad.SubmitReport();
        _state = new Xbox360Report();
        _knownButtons = 0;
    }

    public void SetButton(Xbox360Button button, bool pressed)
    {
        lock (_gate)
        {
            _state.SetButton(button, pressed);
            _knownButtons |= (ushort)button.Value;
        }
    }

    public void SetTrigger(bool left, byte value)
    {
        lock (_gate)
        {
            if (left) _state.LeftTrigger = value; else _state.RightTrigger = value;
        }
    }

    public void SetLeftStick(short x, short y)
    {
        lock (_gate) { _state.LeftStickX = x; _state.LeftStickY = y; }
    }

    public void SetRightStick(short x, short y)
    {
        lock (_gate) { _state.RightStickX = x; _state.RightStickY = y; }
    }

    public Xbox360Report Snapshot()
    {
        lock (_gate) return _state;
    }

    public void Submit()
    {
        if (_pad is null) return;
        Xbox360Report snap;
        lock (_gate) snap = _state;

        // No Nefarius.ViGEm.Client version exposes SetButtonsFull — iterate instead.
        WriteButton(Xbox360Button.A,             snap.Buttons);
        WriteButton(Xbox360Button.B,             snap.Buttons);
        WriteButton(Xbox360Button.X,             snap.Buttons);
        WriteButton(Xbox360Button.Y,             snap.Buttons);
        WriteButton(Xbox360Button.LeftShoulder,  snap.Buttons);
        WriteButton(Xbox360Button.RightShoulder, snap.Buttons);
        WriteButton(Xbox360Button.LeftThumb,     snap.Buttons);
        WriteButton(Xbox360Button.RightThumb,    snap.Buttons);
        WriteButton(Xbox360Button.Start,         snap.Buttons);
        WriteButton(Xbox360Button.Back,          snap.Buttons);
        WriteButton(Xbox360Button.Guide,         snap.Buttons);
        WriteButton(Xbox360Button.Up,            snap.Buttons);
        WriteButton(Xbox360Button.Down,          snap.Buttons);
        WriteButton(Xbox360Button.Left,          snap.Buttons);
        WriteButton(Xbox360Button.Right,         snap.Buttons);

        _pad.LeftTrigger  = snap.LeftTrigger;
        _pad.RightTrigger = snap.RightTrigger;
        _pad.LeftThumbX   = snap.LeftStickX;
        _pad.LeftThumbY   = snap.LeftStickY;
        _pad.RightThumbX  = snap.RightStickX;
        _pad.RightThumbY  = snap.RightStickY;
        _pad.SubmitReport();
    }

    private void WriteButton(Xbox360Button btn, ushort buttons)
        => _pad!.SetButtonState(btn, (buttons & (ushort)btn.Value) != 0);

    public void Neutralize()
    {
        lock (_gate) _state = new Xbox360Report();
        try { Submit(); } catch { }
    }

    public void Dispose()
    {
        try { Neutralize(); } catch { }
        try { _pad?.Disconnect(); } catch { }
        try { _client?.Dispose(); } catch { }
        _pad = null;
        _client = null;
    }
}

public struct Xbox360Report
{
    public ushort Buttons;
    public byte   LeftTrigger;
    public byte   RightTrigger;
    public short  LeftStickX;
    public short  LeftStickY;
    public short  RightStickX;
    public short  RightStickY;

    public void SetButton(Xbox360Button b, bool pressed)
    {
        ushort mask = (ushort)b.Value;
        if (pressed) Buttons |= mask;
        else         Buttons = (ushort)(Buttons & ~mask);
    }
}
