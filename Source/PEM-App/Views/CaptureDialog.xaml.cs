using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using CodKbmBridge.Models;
using CodKbmBridge.Services;
using CodKbmBridge.Themes;

namespace CodKbmBridge.Views;

// Waits for one key, mouse button or wheel step and returns it as an InputTrigger.
// Esc always cancels, so Esc itself cannot be captured here.
public partial class CaptureDialog : PemWindow
{
    public InputTrigger? Captured { get; private set; }
    public bool KeyboardOnly { get; init; }

    private readonly List<ushort> _modifiers = new();

    [DllImport("user32.dll")] private static extern uint MapVirtualKeyW(uint code, uint mapType);
    private const uint MAPVK_VK_TO_VSC_EX = 4;

    public CaptureDialog() : this(null) { }

    public CaptureDialog(string? heading)
    {
        InitializeComponent();
        if (heading is not null) Heading.Text = heading;
        PreviewKeyDown += OnKeyDown;
        PreviewKeyUp += OnKeyUp;
        PreviewMouseDown += OnMouseDown;
        PreviewMouseWheel += OnWheel;
        Loaded += (_, _) =>
        {
            if (KeyboardOnly)
            {
                HintText.Text = Loc.T("S.Capture.HintKeyboard");
                ZoneText.Text = Loc.T("S.Capture.ZoneKeyboard");
            }
            Focus();
        };
    }

    private static bool IsModifier(Key k) =>
        k is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt;

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        e.Handled = true;
        if (key == Key.Escape) { DialogResult = false; return; }

        ushort scan = ScanOf(key);
        if (scan == 0) return;

        if (IsModifier(key) && !KeyboardOnly)
        {
            if (!_modifiers.Contains(scan)) _modifiers.Add(scan);
            // A lone modifier is also a valid key (e.g. LShift for sprint) until another key is pressed.
            Set(new InputTrigger { Kind = InputKind.Key, Code = scan });
            CaptureText.Text = KeyNames.FromScan(scan) + " …";
            return;
        }

        var mods = new List<ushort>(_modifiers);
        mods.Remove(scan);
        Set(new InputTrigger
        {
            Kind = mods.Count > 0 && !KeyboardOnly ? InputKind.Chord : InputKind.Key,
            Code = scan,
            Modifiers = KeyboardOnly ? new List<ushort>() : mods,
        });
    }

    private void OnKeyUp(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (IsModifier(key))
        {
            _modifiers.Remove(ScanOf(key));
            if (Captured is not null) CaptureText.Text = Captured.Describe();
        }
        e.Handled = true;
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        // Clicks on OK / Cancel / the title-bar buttons operate the dialog; they are not captured.
        if (KeyboardOnly || IsInsideButton(e.OriginalSource as DependencyObject)) return;

        ushort id = e.ChangedButton switch
        {
            MouseButton.Left     => 1,
            MouseButton.Right    => 2,
            MouseButton.Middle   => 3,
            MouseButton.XButton1 => 4,
            MouseButton.XButton2 => 5,
            _ => (ushort)0,
        };
        if (id == 0) return;
        Set(new InputTrigger { Kind = InputKind.MouseButton, Code = id });
        e.Handled = true;
    }

    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        if (KeyboardOnly) return;
        Set(new InputTrigger { Kind = e.Delta > 0 ? InputKind.MouseWheelUp : InputKind.MouseWheelDown });
        e.Handled = true;
    }

    private void Set(InputTrigger t)
    {
        Captured = t;
        CaptureText.Text = t.Describe();
        OkButton.IsEnabled = true;
    }

    private static bool IsInsideButton(DependencyObject? d)
    {
        while (d is not null)
        {
            if (d is ButtonBase) return true;
            d = d is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(d)
                : LogicalTreeHelper.GetParent(d);
        }
        return false;
    }

    // WPF key -> set-1 scan code as Interception reports it (0xE000 = extended).
    private static ushort ScanOf(Key k)
    {
        int vk = KeyInterop.VirtualKeyFromKey(k);
        if (vk == 0) return 0;
        uint sc = MapVirtualKeyW((uint)vk, MAPVK_VK_TO_VSC_EX);
        if (sc == 0) return 0;
        ushort code = (ushort)(sc & 0xFF);
        if ((sc & 0xFF00) == 0xE000) code |= KeyNames.Extended;
        return code;
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = Captured is not null;
    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
