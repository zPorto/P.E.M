using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace CodKbmBridge.Themes;

// Base for every P.E.M window: dark custom title bar (PemWindowStyle in
// Themes/Dark.xaml), dark DWM frame and rounded corners on Windows 11.
// Implicit Window styles never reach derived window classes, so the style is
// attached here by resource reference instead.
public class PemWindow : Window
{
    private FrameworkElement? _frame;

    public PemWindow()
    {
        SetResourceReference(StyleProperty, "PemWindowStyle");

        CommandBindings.Add(new CommandBinding(SystemCommands.CloseWindowCommand,    (_, _) => SystemCommands.CloseWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.MinimizeWindowCommand, (_, _) => SystemCommands.MinimizeWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.MaximizeWindowCommand, (_, _) => SystemCommands.MaximizeWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.RestoreWindowCommand,  (_, _) => SystemCommands.RestoreWindow(this)));
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _frame = GetTemplateChild("PART_Frame") as FrameworkElement;
        UpdateFrameInset();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;

        // Attributes unsupported by older Windows builds just return an error; nothing to undo.
        int on = 1;
        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, sizeof(int));
        int round = DWMWCP_ROUND;
        DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
        int border = 0x003A2A22; // COLORREF (0x00BBGGRR) of the Divider color #222A3A
        DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref border, sizeof(int));
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        UpdateFrameInset();
    }

    // A maximized WindowChrome window overhangs the monitor by the resize frame;
    // pad the content by that amount so nothing is clipped.
    private void UpdateFrameInset()
    {
        if (_frame is null) return;
        _frame.Margin = WindowState == WindowState.Maximized
            ? new Thickness(MaximizedOverhangDips())
            : new Thickness(0);
    }

    private double MaximizedOverhangDips()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return 8;
        uint dpi = GetDpiForWindow(hwnd);
        if (dpi == 0) return 8;
        int px = GetSystemMetricsForDpi(SM_CXSIZEFRAME, dpi) + GetSystemMetricsForDpi(SM_CXPADDEDBORDER, dpi);
        return px * 96.0 / dpi;
    }

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE  = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWA_BORDER_COLOR             = 34;
    private const int DWMWCP_ROUND                   = 2;
    private const int SM_CXSIZEFRAME                 = 32;
    private const int SM_CXPADDEDBORDER              = 92;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);
}
