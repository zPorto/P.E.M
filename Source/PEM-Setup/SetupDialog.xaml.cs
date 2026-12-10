using System.Windows;
using System.Windows.Media;

namespace PEMSetup;

// Dark replacement for MessageBox in the installer.
public partial class SetupDialog : PemWindow
{
    private SetupDialog(string message, string title, bool confirm, string yesText, bool warning)
    {
        InitializeComponent();
        Title = title;
        MessageText.Text = message;
        if (warning && !confirm)
        {
            Badge.Background = (Brush)FindResource("WarnDim");
            Glyph.Data = (Geometry)FindResource("Icon.Warn");
            Glyph.Stroke = (Brush)FindResource("Warn");
        }
        if (confirm)
        {
            BtnNo.Visibility = Visibility.Visible;
            BtnYes.Content = yesText;
            BtnYes.Style = (Style)FindResource("DangerButton");
            Badge.Background = (Brush)FindResource("WarnDim");
            Glyph.Data = (Geometry)FindResource("Icon.Warn");
            Glyph.Stroke = (Brush)FindResource("Warn");
        }
        else
        {
            BtnYes.IsCancel = true;
        }
    }

    public static void Info(Window? owner, string message, string title, bool warning = false)
    {
        var d = new SetupDialog(message, title, confirm: false, yesText: Lang.T("S.Dlg.Ok"), warning);
        if (owner is not null) d.Owner = owner;
        else { d.WindowStartupLocation = WindowStartupLocation.CenterScreen; d.ShowInTaskbar = true; }
        d.ShowDialog();
    }

    // danger: red confirm button (destructive action); otherwise the normal blue one.
    public static bool Confirm(Window owner, string message, string title, string yesText, bool danger = true)
    {
        var d = new SetupDialog(message, title, confirm: true, yesText: yesText, warning: true) { Owner = owner };
        if (!danger)
        {
            d.BtnYes.Style = (Style)d.FindResource("Primary");
            d.Badge.Background = (Brush)d.FindResource("AccentSoft");
            d.Glyph.Data = (Geometry)d.FindResource("Icon.Info");
            d.Glyph.Stroke = (Brush)d.FindResource("Cyan");
        }
        return d.ShowDialog() == true;
    }

    // Confirmation with one extra choice (a check box under the message).
    public static (bool Ok, bool Option) ConfirmWithOption(Window owner, string message, string title, string yesText,
                                                           string optionText, string optionTip)
    {
        var d = new SetupDialog(message, title, confirm: true, yesText: yesText, warning: true) { Owner = owner };
        d.Option.Content = new System.Windows.Controls.TextBlock { Text = optionText, TextWrapping = TextWrapping.Wrap };
        d.Option.ToolTip = optionTip;
        d.Option.Visibility = Visibility.Visible;
        bool ok = d.ShowDialog() == true;
        return (ok, ok && d.Option.IsChecked == true);
    }

    private void Yes_Click(object sender, RoutedEventArgs e) { DialogResult = true; }
    private void No_Click(object sender, RoutedEventArgs e)  { DialogResult = false; }
}
