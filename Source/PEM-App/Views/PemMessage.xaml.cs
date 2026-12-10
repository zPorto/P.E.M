using System.Windows;
using System.Windows.Media;
using CodKbmBridge.Themes;

namespace CodKbmBridge.Views;

public enum PemMessageKind { Info, Warning, Error }

// Dark replacement for MessageBox, used for every message P.E.M shows.
public partial class PemMessage : PemWindow
{
    private PemMessage(string message, string title, PemMessageKind kind, string? yesText, bool confirm)
    {
        InitializeComponent();
        Title = title;
        MessageText.Text = message;

        if (kind != PemMessageKind.Info)
        {
            Badge.Background = (Brush)FindResource(kind == PemMessageKind.Error ? "DangerDimBrush" : "WarnDimBrush");
            Glyph.Data = (Geometry)FindResource("Icon.Warn");
            Glyph.Stroke = (Brush)FindResource(kind == PemMessageKind.Error ? "DangerBrush" : "WarnBrush");
        }

        if (confirm)
        {
            BtnNo.Visibility = Visibility.Visible;
            if (yesText is not null) BtnYes.Content = yesText;
        }
        else
        {
            BtnYes.IsCancel = true;
        }
    }

    private static bool? Run(PemMessage dlg)
    {
        var owner = Application.Current?.MainWindow;
        if (owner is not null && owner != dlg && owner.IsVisible) dlg.Owner = owner;
        else dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return dlg.ShowDialog();
    }

    public static void Show(string message, string title, PemMessageKind kind = PemMessageKind.Info) =>
        Run(new PemMessage(message, title, kind, null, confirm: false));

    public static bool Confirm(string message, string title, string yesText, PemMessageKind kind = PemMessageKind.Warning) =>
        Run(new PemMessage(message, title, kind, yesText, confirm: true)) == true;

    // Message with a "don't show this again" box; returns whether it was ticked.
    public static bool ShowWithOptOut(string message, string title, string optOutText, PemMessageKind kind = PemMessageKind.Info)
    {
        var dlg = new PemMessage(message, title, kind, null, confirm: false);
        dlg.OptOut.Content = optOutText;
        dlg.OptOut.Visibility = Visibility.Visible;
        Run(dlg);
        return dlg.OptOut.IsChecked == true;
    }

    private void Yes_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    private void No_Click(object sender, RoutedEventArgs e)  => DialogResult = false;
}
