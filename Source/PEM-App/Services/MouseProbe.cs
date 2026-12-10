using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Interop;
using System.Windows.Threading;

namespace CodKbmBridge.Services;

// Tells which Windows device each Interception mouse is. Interception only reports a
// hardware id, and identical receivers share one (measured: a G915 X keyboard receiver and
// a G Pro X Superlight receiver are both HID\VID_046D&PID_C547&REV_0402&MI_00). A
// zero-movement packet sent to Interception device N reaches Windows as input from that
// exact device, and Raw Input names it (measured on the same PC: #12 -> instance
// 8&2e2fbfc8, "LIGHTSPEED Receiver"; #13 -> 8&1a07566c, "G915 X LIGHTSPEED").
// The packet has no movement and no buttons, so the cursor does not move.
public static class MouseProbe
{
    // Each device is probed in two rounds; a device counts as identified only when both
    // rounds name the same Windows device (a real mouse sending an empty packet at the
    // same moment cannot fake a match twice).
    private const int Rounds = 2;
    private const int WaitPerDeviceMs = 120;

    // device number -> Windows device instance id (e.g. HID\VID_046D&PID_C547&MI_00\8&2E2FBFC8&0&0000).
    // Devices that could not be identified are left out. send(device) must send one empty
    // mouse packet to that Interception device.
    public static Dictionary<int, string> Identify(IReadOnlyList<int> devices, Action<int> send)
    {
        var result = new Dictionary<int, string>();
        if (devices.Count == 0) return result;
        Exception? error = null;
        var t = new Thread(() =>
        {
            try { Run(devices, send, result); }
            catch (Exception ex) { error = ex; }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        }) { IsBackground = true, Name = "Mouse-Probe" };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        if (!t.Join(TimeSpan.FromSeconds(5)))
            DebugLog.Write("mouse", "probe timed out");
        if (error is not null) DebugLog.Write("mouse", "probe failed: " + error.Message);
        return result;
    }

    private static void Run(IReadOnlyList<int> devices, Action<int> send, Dictionary<int, string> result)
    {
        IntPtr? lastEvent = null;
        using var src = new HwndSource(new HwndSourceParameters("PEM-MouseProbe") { ParentWindow = HWND_MESSAGE, Width = 0, Height = 0 });
        src.AddHook((IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled) =>
        {
            if (msg == WM_INPUT && ReadEmptyMousePacket(l) is { } dev) lastEvent ??= dev;
            return IntPtr.Zero;
        });

        var rid = new[] { new RAWINPUTDEVICE { usUsagePage = 1, usUsage = 2, dwFlags = RIDEV_INPUTSINK, hwndTarget = src.Handle } };
        if (!RegisterRawInputDevices(rid, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>()))
            throw new InvalidOperationException("RegisterRawInputDevices failed: " + Marshal.GetLastWin32Error());
        try
        {
            var seen = new Dictionary<int, List<string?>>();
            for (int round = 0; round < Rounds; round++)
            {
                foreach (var d in devices)
                {
                    PumpUntil(() => false, 0);       // handle anything still queued
                    lastEvent = null;
                    send(d);
                    PumpUntil(() => lastEvent is not null, WaitPerDeviceMs);
                    string? instance = lastEvent is { } h ? InstanceIdFromInterfacePath(DeviceInterfacePath(h)) : null;
                    if (!seen.TryGetValue(d, out var list)) seen[d] = list = new List<string?>();
                    list.Add(instance);
                }
            }
            foreach (var (d, list) in seen)
                if (list.Count == Rounds && list[0] is { } first &&
                    list.All(x => string.Equals(x, first, StringComparison.OrdinalIgnoreCase)))
                    result[d] = first;

            // Two devices cannot be the same Windows device: drop any such pair.
            foreach (var dup in result.GroupBy(kv => kv.Value, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).ToList())
                foreach (var kv in dup) result.Remove(kv.Key);
        }
        finally
        {
            rid[0].dwFlags = RIDEV_REMOVE;
            rid[0].hwndTarget = IntPtr.Zero;
            RegisterRawInputDevices(rid, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
        }
    }

    // Handles this thread's messages until done() or the time is up; wakes as soon as input arrives.
    private static void PumpUntil(Func<bool> done, int timeoutMs)
    {
        long end = Environment.TickCount64 + timeoutMs;
        while (true)
        {
            while (PeekMessageW(out var msg, IntPtr.Zero, 0, 0, PM_REMOVE))
            {
                TranslateMessage(ref msg);
                DispatchMessageW(ref msg);
            }
            if (done()) return;
            long left = end - Environment.TickCount64;
            if (left <= 0) return;
            MsgWaitForMultipleObjectsEx(0, IntPtr.Zero, (uint)left, QS_ALLINPUT, MWMO_INPUTAVAILABLE);
        }
    }

    // The device of a mouse packet with no movement, no buttons and no wheel; null otherwise.
    private static IntPtr? ReadEmptyMousePacket(IntPtr hRawInput)
    {
        uint headerSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
        uint size = 0;
        GetRawInputData(hRawInput, RID_INPUT, IntPtr.Zero, ref size, headerSize);
        if (size == 0 || size > 1024) return null;
        var buf = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetRawInputData(hRawInput, RID_INPUT, buf, ref size, headerSize) != size) return null;
            var h = Marshal.PtrToStructure<RAWINPUTHEADER>(buf);
            if (h.dwType != RIM_TYPEMOUSE || h.hDevice == IntPtr.Zero) return null;
            var m = Marshal.PtrToStructure<RAWMOUSE>(buf + (int)headerSize);
            bool empty = m.lLastX == 0 && m.lLastY == 0 && m.usButtonFlags == 0 && (m.usFlags & MOUSE_MOVE_ABSOLUTE) == 0;
            return empty ? h.hDevice : null;
        }
        finally { Marshal.FreeHGlobal(buf); }
    }

    private static string? DeviceInterfacePath(IntPtr hDevice)
    {
        uint size = 0;
        GetRawInputDeviceInfoW(hDevice, RIDI_DEVICENAME, null, ref size);
        if (size == 0 || size > 1024) return null;
        var sb = new StringBuilder((int)size + 1);
        return GetRawInputDeviceInfoW(hDevice, RIDI_DEVICENAME, sb, ref size) == uint.MaxValue ? null : sb.ToString();
    }

    // \\?\HID#VID_046D&PID_C547&MI_00#8&2e2fbfc8&0&0000#{378de44c-...}
    //   -> HID\VID_046D&PID_C547&MI_00\8&2e2fbfc8&0&0000
    public static string? InstanceIdFromInterfacePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var p = path.Trim();
        foreach (var prefix in new[] { @"\\?\", @"\??\", @"\\.\" })
            if (p.StartsWith(prefix, StringComparison.Ordinal)) { p = p[prefix.Length..]; break; }
        int guid = p.LastIndexOf("#{", StringComparison.Ordinal);
        if (guid > 0) p = p[..guid];
        p = p.Replace('#', '\\');
        return p.Count(c => c == '\\') >= 2 ? p : null;
    }

    // ---- Win32 ------------------------------------------------------------------------

    private static readonly IntPtr HWND_MESSAGE = new(-3);
    private const int WM_INPUT = 0x00FF;
    private const uint RID_INPUT = 0x10000003;
    private const uint RIDI_DEVICENAME = 0x20000007;
    private const uint RIM_TYPEMOUSE = 0;
    private const uint RIDEV_REMOVE = 0x00000001;
    private const uint RIDEV_INPUTSINK = 0x00000100;
    private const ushort MOUSE_MOVE_ABSOLUTE = 0x01;

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTDEVICE { public ushort usUsagePage, usUsage; public uint dwFlags; public IntPtr hwndTarget; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTHEADER { public uint dwType, dwSize; public IntPtr hDevice, wParam; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWMOUSE
    {
        public ushort usFlags;
        public ushort pad;
        public ushort usButtonFlags, usButtonData;
        public uint ulRawButtons;
        public int lLastX, lLastY;
        public uint ulExtraInformation;
    }

    private const uint PM_REMOVE = 0x0001, QS_ALLINPUT = 0x04FF, MWMO_INPUTAVAILABLE = 0x0004;

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public int ptX, ptY; public uint lPrivate; }

    [DllImport("user32.dll")]
    private static extern bool PeekMessageW(out MSG msg, IntPtr hwnd, uint min, uint max, uint remove);
    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG msg);
    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessageW(ref MSG msg);
    [DllImport("user32.dll")]
    private static extern uint MsgWaitForMultipleObjectsEx(uint count, IntPtr handles, uint ms, uint wakeMask, uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] devices, uint count, uint size);
    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(IntPtr hRawInput, uint command, IntPtr data, ref uint size, uint headerSize);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint GetRawInputDeviceInfoW(IntPtr hDevice, uint command, StringBuilder? data, ref uint size);
}
