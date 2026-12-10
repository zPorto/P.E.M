using System;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using CodKbmBridge.Models;
using CodKbmBridge.ViewModels;

namespace CodKbmBridge.Views;

public partial class AimView : UserControl
{
    private ProfileViewModel? _profile;

    public AimView()
    {
        InitializeComponent();
        Editor.Changed += () => Vm?.ActiveProfile?.CurveEdited();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is MainViewModel o) { o.PropertyChanged -= OnVm; o.ConfigReloaded -= Follow; }
            if (e.NewValue is MainViewModel n) { n.PropertyChanged += OnVm; n.ConfigReloaded += Follow; }
            Follow();
        };
    }

    private MainViewModel? Vm => DataContext as MainViewModel;

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.ActiveProfile)) Follow();
    }

    // The curve editor redraws when a preset or the exponent replaced the points.
    private void Follow()
    {
        if (_profile is not null) _profile.CurveReplaced -= Editor.Reload;
        _profile = Vm?.ActiveProfile;
        if (_profile is not null) _profile.CurveReplaced += Editor.Reload;
        Editor.Reload();
    }

    private void ResetCurve_Click(object sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm) return;
        vm.ResetCurveCommand.Execute(null);
        Editor.Reload();
    }

    private void CurvePreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string tag } || Vm?.ActiveProfile is not { } p) return;
        if (!Enum.TryParse<CurvePreset>(tag, out var preset)) return;
        if (preset == CurvePreset.Custom)
        {
            p.CurvePreset = CurvePreset.Custom;     // keeps the current points; drag them to shape the curve
            return;
        }
        p.ApplyCurvePreset(preset);
    }

    private void MovePreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string tag } || Vm?.ActiveProfile is not { } p) return;
        var parts = tag.Split(',');
        if (parts.Length != 3) return;
        p.SetMovementAngles(double.Parse(parts[0], CultureInfo.InvariantCulture),
                            double.Parse(parts[1], CultureInfo.InvariantCulture),
                            double.Parse(parts[2], CultureInfo.InvariantCulture));
        p.MoveTiltPercent = 100;
    }
}
