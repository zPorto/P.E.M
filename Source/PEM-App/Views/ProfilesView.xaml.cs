using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CodKbmBridge.Services;
using CodKbmBridge.ViewModels;

namespace CodKbmBridge.Views;

public partial class ProfilesView : UserControl
{
    public ProfilesView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is MainViewModel o) o.PropertyChanged -= OnVm;
            if (e.NewValue is MainViewModel n) { n.PropertyChanged += OnVm; ShowName(); }
        };
    }

    private MainViewModel? Vm => DataContext as MainViewModel;

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.ActiveProfile)) ShowName();
    }

    private void ShowName() => NameBox.Text = Vm?.ActiveProfile?.Name ?? "";

    // Renames go through the view model so names stay unique and the active profile follows.
    private void Commit()
    {
        var vm = Vm;
        var p = vm?.ActiveProfile;
        if (vm is null || p is null) return;
        var name = NameBox.Text.Trim();
        if (name == p.Name) return;
        if (name.Length == 0 || !vm.IsNameFree(name, p))
        {
            PemMessage.Show(Loc.T(name.Length == 0 ? "S.Msg.NameEmpty" : "S.Msg.NameTaken"), Loc.T("S.Nav.Profiles"), PemMessageKind.Warning);
            ShowName();
            return;
        }
        vm.CommitRename(p, name);
    }

    private void NameBox_LostFocus(object sender, RoutedEventArgs e) => Commit();

    private void NameBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { Commit(); e.Handled = true; }
        else if (e.Key == Key.Escape) { ShowName(); e.Handled = true; }
    }
}
