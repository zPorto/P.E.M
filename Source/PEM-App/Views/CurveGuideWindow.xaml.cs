using System.Windows;

namespace CodKbmBridge.Views;

// "How to choose a curve": the aim chain, the distance test, and the MW4 measurements.
public partial class CurveGuideWindow : CodKbmBridge.Themes.PemWindow
{
    public CurveGuideWindow() { InitializeComponent(); }
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
