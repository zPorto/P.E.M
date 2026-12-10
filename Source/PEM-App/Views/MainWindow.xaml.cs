using System;
using System.ComponentModel;
using System.Windows;
using CodKbmBridge.Themes;
using CodKbmBridge.ViewModels;

namespace CodKbmBridge.Views;

public partial class MainWindow : PemWindow
{
    public MainWindow()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => UpdateLive();
        StateChanged += (_, _) => UpdateLive();
        // Coming back to the window after installing something elsewhere: check again.
        Activated += (_, _) => (DataContext as MainViewModel)?.Requirements.CheckSoon();
    }

    // The live controller preview only runs while the window is actually on screen.
    private void UpdateLive() =>
        (DataContext as MainViewModel)?.SetLiveUpdates(IsVisible && WindowState != WindowState.Minimized);

    private bool _exiting;

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_exiting) return;
        // Settings decide: hide to the tray (P.E.M keeps running) or quit after a confirmation.
        e.Cancel = true;
        bool? quit = (DataContext as MainViewModel)?.HandleWindowClose() ?? false;
        if (quit is null) return;
        if (quit == true)
        {
            _exiting = true;
            Application.Current.Shutdown();
            return;
        }
        Hide();
    }
}
