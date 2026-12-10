using System.Windows;

namespace CodKbmBridge.Views;

public partial class OptimalSettingsWindow : CodKbmBridge.Themes.PemWindow
{
    public OptimalSettingsWindow() { InitializeComponent(); }
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
