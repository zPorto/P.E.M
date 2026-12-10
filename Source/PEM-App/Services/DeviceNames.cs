using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace CodKbmBridge.Services;

// Turns an Interception hardware id (e.g. HID\VID_1B1C&PID_0A6B&MI_04) into the
// product name the device reports over USB ("bus reported device description").
public static class DeviceNames
{
    private const uint DIGCF_PRESENT = 0x2, DIGCF_ALLCLASSES = 0x4;
    private const uint SPDRP_HARDWAREID = 0x1;
    private const uint DEVPROP_TYPE_STRING = 0x12;
    private static readonly IntPtr INVALID_HANDLE = new(-1);

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVINFO_DATA
    {
        public uint cbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DEVPROPKEY
    {
        public Guid fmtid;
        public uint pid;
    }

    private static DEVPROPKEY BusReportedDeviceDesc = new() { fmtid = new Guid("540b947e-8b40-45bc-a8a2-6a0b894cbda2"), pid = 4 };
    private static DEVPROPKEY FriendlyName           = new() { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 14 };
    private static DEVPROPKEY DeviceName             = new() { fmtid = new Guid("b725f130-47ef-101a-a5f1-02608c9eebac"), pid = 10 };
    private static DEVPROPKEY LocationInfo           = new() { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 15 };

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevsW(IntPtr classGuid, string? enumerator, IntPtr hwnd, uint flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref SP_DEVINFO_DATA data);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceRegistryPropertyW(IntPtr set, ref SP_DEVINFO_DATA data, uint prop,
        out uint type, byte[]? buffer, uint size, out uint required);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern uint CM_Get_DevNode_PropertyW(uint devInst, ref DEVPROPKEY key, out uint type,
        byte[]? buffer, ref uint size, uint flags);
    [DllImport("cfgmgr32.dll")]
    private static extern uint CM_Get_Parent(out uint parent, uint devInst, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern uint CM_Locate_DevNodeW(out uint devInst, string deviceId, uint flags);

    private static readonly Dictionary<string, string> Vendors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["046D"] = "Logitech", ["1532"] = "Razer", ["1038"] = "SteelSeries",
        ["1B1C"] = "Corsair", ["045E"] = "Microsoft",
    };

    // Hardware id (first string of the multi-sz) -> the names of every present device
    // with that id. Two receivers of one model share an id (measured: two Logitech
    // LIGHTSPEED receivers, HID\VID_046D&PID_C547&MI_00), so one id can have two names.
    public static Dictionary<string, List<string>> Resolve(IEnumerable<string> hardwareIds)
    {
        var wanted = new HashSet<string>(hardwareIds, StringComparer.OrdinalIgnoreCase);
        var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        if (wanted.Count == 0) return result;

        IntPtr set = SetupDiGetClassDevsW(IntPtr.Zero, null, IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
        if (set == INVALID_HANDLE || set == IntPtr.Zero) return result;
        try
        {
            var data = new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf<SP_DEVINFO_DATA>() };
            for (uint i = 0; i < 4096 && SetupDiEnumDeviceInfo(set, i, ref data); i++)
            {
                var hwid = FirstHardwareId(set, ref data);
                if (hwid is null || !wanted.Contains(hwid)) continue;
                var name = NameFromNode(data.DevInst);
                if (string.IsNullOrWhiteSpace(name)) continue;
                if (!result.TryGetValue(hwid, out var list)) result[hwid] = list = new List<string>();
                list.Add(name!);
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return result;
    }

    // Name for the UI; never returns the raw id. Ids shared by several devices list
    // all their names, because Interception does not say which device is which.
    public static string Display(string hwid, IReadOnlyDictionary<string, List<string>> resolved)
    {
        var vendor = VendorOf(hwid);
        if (resolved.TryGetValue(hwid, out var names) && names.Count > 0)
        {
            var distinct = new List<string>();
            foreach (var n in names) if (!distinct.Contains(n, StringComparer.OrdinalIgnoreCase)) distinct.Add(n);
            var joined = string.Join(" / ", distinct);
            return vendor is not null && !joined.Contains(vendor, StringComparison.OrdinalIgnoreCase)
                ? $"{vendor}: {joined}" : joined;
        }
        var m = Regex.Match(hwid, @"VID_([0-9A-F]{4}).*?PID_([0-9A-F]{4})", RegexOptions.IgnoreCase);
        if (!m.Success) return Loc.T("S.Mouse.Unknown");
        return $"{vendor ?? Loc.T("S.Mouse.Generic")} ({m.Groups[1].Value.ToUpperInvariant()}:{m.Groups[2].Value.ToUpperInvariant()})";
    }

    // Name of one exact Windows device (an instance id from MouseProbe) and the USB port
    // its receiver is plugged into; null when the device is not present.
    public static (string Name, int? Port)? DescribeInstance(string instanceId, string hwid)
    {
        if (CM_Locate_DevNodeW(out uint devInst, instanceId, 0) != 0) return null;
        var name = NameFromNode(devInst);
        string display;
        var vendor = VendorOf(hwid);
        if (string.IsNullOrWhiteSpace(name)) display = Display(hwid, new Dictionary<string, List<string>>());
        else display = vendor is not null && !name!.Contains(vendor, StringComparison.OrdinalIgnoreCase) ? $"{vendor} {name}" : name!;
        return (display, UsbPort(devInst));
    }

    // "Port_#0003.Hub_#0003" on the USB device above the HID node -> 3.
    private static int? UsbPort(uint devInst)
    {
        uint node = devInst;
        for (int depth = 0; depth < 4; depth++)
        {
            if (PortFromLocation(StringProp(node, ref LocationInfo)) is { } port) return port;
            if (CM_Get_Parent(out uint parent, node, 0) != 0) break;
            node = parent;
        }
        return null;
    }

    public static int? PortFromLocation(string? location)
    {
        if (string.IsNullOrEmpty(location)) return null;
        var m = Regex.Match(location, @"Port_#(\d+)", RegexOptions.IgnoreCase);
        return m.Success && int.TryParse(m.Groups[1].Value, out int port) && port > 0 ? port : null;
    }

    // Labels for a list of mice: a name shared by several entries gets the USB port, and
    // when that does not tell them apart either, a running number.
    public static List<string> Label(IReadOnlyList<(string Name, int? Port)> items, string portFormat, string numberFormat)
    {
        var labels = items.Select(i => i.Name).ToList();
        foreach (var group in Enumerable.Range(0, items.Count).GroupBy(i => items[i].Name, StringComparer.OrdinalIgnoreCase))
        {
            var idx = group.ToList();
            if (idx.Count < 2) continue;
            bool portsTell = idx.All(i => items[i].Port is not null) && idx.Select(i => items[i].Port).Distinct().Count() == idx.Count;
            for (int k = 0; k < idx.Count; k++)
            {
                int i = idx[k];
                labels[i] = portsTell
                    ? $"{items[i].Name}  ·  {string.Format(portFormat, items[i].Port)}"
                    : $"{items[i].Name}  ·  {string.Format(numberFormat, k + 1)}";
            }
        }
        return labels;
    }

    private static string? VendorOf(string hwid)
    {
        var m = Regex.Match(hwid, @"VID_([0-9A-F]{4})", RegexOptions.IgnoreCase);
        return m.Success && Vendors.TryGetValue(m.Groups[1].Value, out var v) ? v : null;
    }

    private static string? FirstHardwareId(IntPtr set, ref SP_DEVINFO_DATA data)
    {
        SetupDiGetDeviceRegistryPropertyW(set, ref data, SPDRP_HARDWAREID, out _, null, 0, out uint need);
        if (need == 0 || need > 64 * 1024) return null;
        var buf = new byte[need];
        if (!SetupDiGetDeviceRegistryPropertyW(set, ref data, SPDRP_HARDWAREID, out _, buf, need, out _)) return null;
        var multi = System.Text.Encoding.Unicode.GetString(buf);
        int nul = multi.IndexOf('\0');
        return nul > 0 ? multi[..nul] : multi.Length > 0 ? multi : null;
    }

    // Walks from the HID mouse node up to its USB device (3 levels). A device name that
    // is not a Windows class default ("HID-compliant mouse", "USB Composite Device", ...)
    // wins, because receiver software renames the USB device after what is paired
    // (measured: "G915 X LIGHTSPEED", "LIGHTSPEED Receiver"); otherwise the first
    // product string the device reports over USB ("CORSAIR HS80 RGB Wireless Gaming Receiver").
    private static string? NameFromNode(uint devInst)
    {
        uint node = devInst;
        string? bus = null;
        for (int depth = 0; depth < 3; depth++)
        {
            var name = StringProp(node, ref FriendlyName) ?? StringProp(node, ref DeviceName);
            if (!string.IsNullOrWhiteSpace(name) && !IsClassDefaultName(name!)) return name!.Trim();
            bus ??= NonEmpty(StringProp(node, ref BusReportedDeviceDesc));
            if (CM_Get_Parent(out uint parent, node, 0) != 0) break;
            node = parent;
        }
        return bus;
    }

    private static string? NonEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    // Names Windows gives every HID / USB input node, in English and Portuguese.
    public static bool IsClassDefaultName(string name) =>
        Regex.IsMatch(name, @"\b(HID|USB)\b", RegexOptions.IgnoreCase) &&
        Regex.IsMatch(name, @"mouse|input|composite|entrada|composto|compat[ií]vel|compliant|receptor gen", RegexOptions.IgnoreCase);

    private static string? StringProp(uint devInst, ref DEVPROPKEY key)
    {
        uint size = 0;
        CM_Get_DevNode_PropertyW(devInst, ref key, out _, null, ref size, 0);
        if (size == 0 || size > 4096) return null;
        var buf = new byte[size];
        if (CM_Get_DevNode_PropertyW(devInst, ref key, out uint type, buf, ref size, 0) != 0) return null;
        if (type != DEVPROP_TYPE_STRING) return null;
        return System.Text.Encoding.Unicode.GetString(buf).TrimEnd('\0');
    }
}
