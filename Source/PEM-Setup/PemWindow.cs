using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace PEMSetup;

// Base for every Setup window: dark custom title bar (PemWindowStyle in App.xaml),
// dark DWM frame and rounded corners on Windows 11. Implicit Window styles never
// reach derived window classes, so the style is attached by resource reference.
public class PemWindow : Window
{
    public PemWindow()
    {
        SetResourceReference(StyleProperty, "PemWindowStyle");
        CommandBindings.Add(new CommandBinding(SystemCommands.CloseWindowCommand,    (_, _) => SystemCommands.CloseWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.MinimizeWindowCommand, (_, _) => SystemCommands.MinimizeWindow(this)));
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
        int border = 0x00442C23; // COLORREF (0x00BBGGRR) of the Divider color #232C44
        DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref border, sizeof(int));
    }

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE  = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWA_BORDER_COLOR             = 34;
    private const int DWMWCP_ROUND                   = 2;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
