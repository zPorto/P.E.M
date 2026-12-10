using System;
using System.Collections.Generic;
using System.Text;
using static CodKbmBridge.Interception.InterceptionNative;

namespace CodKbmBridge.Interception;

internal sealed class InterceptionContext : IDisposable
{
    public IntPtr Handle { get; private set; }
    private Predicate? _mouseFilter;
    private Predicate? _kbFilter;

    public InterceptionContext()
    {
        Handle = interception_create_context();
        if (Handle == IntPtr.Zero)
            throw new InvalidOperationException(
                "interception_create_context returned NULL. The Interception driver is not installed or not running. " +
                "Install it with PEMSetup.exe (or 'Driver.exe /install' from an elevated prompt) and reboot.");
    }

    // selectedMouseDevice: the Interception device number the mouse had when it was picked.
    // It is used while that device still has the picked hardware id, because two receivers
    // of one model share an id; otherwise every mouse with that id is captured.
    // Returns the device number actually filtered (0 = by id or all mice).
    public int SetFilters(string? selectedMouseHwid, int selectedMouseDevice)
    {
        // Keyboard: capture all, always (so the toggle key works regardless of arming).
        _kbFilter = _ => 1;
        interception_set_filter(Handle, _kbFilter, F_KEY_ALL);

        int exact = 0;
        if (string.IsNullOrEmpty(selectedMouseHwid))
        {
            _mouseFilter = _ => 1;
        }
        else
        {
            if (selectedMouseDevice > INTERCEPTION_MAX_KEYBOARD && selectedMouseDevice <= INTERCEPTION_MAX_DEVICE &&
                string.Equals(GetHwid(selectedMouseDevice), selectedMouseHwid, StringComparison.OrdinalIgnoreCase))
                exact = selectedMouseDevice;
            int pick = exact;
            _mouseFilter = device =>
            {
                if (interception_is_mouse(device) == 0) return 0;
                if (pick != 0) return device == pick ? 1 : 0;
                return string.Equals(GetHwid(device), selectedMouseHwid, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            };
        }
        interception_set_filter(Handle, _mouseFilter, F_MOUSE_ALL);
        return exact;
    }

    public void ClearFilters()
    {
        Predicate none = _ => 0;
        interception_set_filter(Handle, none, 0);
        interception_set_filter(Handle, none, 0);
    }

    public int Wait(uint timeoutMs) => interception_wait_with_timeout(Handle, timeoutMs);

    public int Receive(int device, ref Stroke s) => interception_receive(Handle, device, ref s, 1);

    public void Send(int device, ref Stroke s) => interception_send(Handle, device, ref s, 1);

    // A mouse packet with no movement and no buttons (see MouseProbe).
    public void SendEmptyMouse(int device)
    {
        var s = new Stroke();
        interception_send(Handle, device, ref s, 1);
    }

    public bool IsMouse(int device)    => interception_is_mouse(device)    != 0;
    public bool IsKeyboard(int device) => interception_is_keyboard(device) != 0;

    public string GetHwid(int device)
    {
        var sb = new StringBuilder(1024);
        interception_get_hardware_id(Handle, device, sb, (uint)(sb.Capacity * 2));
        return sb.ToString();
    }

    public IEnumerable<(int Device, string Hwid)> EnumerateMice()
    {
        for (int d = INTERCEPTION_MAX_KEYBOARD + 1; d <= INTERCEPTION_MAX_DEVICE; d++)
        {
            var hwid = GetHwid(d);
            if (!string.IsNullOrWhiteSpace(hwid))
                yield return (d, hwid);
        }
    }

    public void Dispose()
    {
        if (Handle != IntPtr.Zero)
        {
            try { ClearFilters(); } catch { }
            interception_destroy_context(Handle);
            Handle = IntPtr.Zero;
        }
    }
}
