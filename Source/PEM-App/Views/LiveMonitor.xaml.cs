using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CodKbmBridge.Models;
using CodKbmBridge.Services;
using CodKbmBridge.ViewModels;

namespace CodKbmBridge.Views;

public partial class LiveMonitor : UserControl
{
    // XInput button bits (XINPUT_GAMEPAD_*), as carried in Xbox360Report.Buttons.
    private static readonly (PadControl Control, ushort Mask)[] PadButtons =
    {
        (PadControl.A, 0x1000), (PadControl.B, 0x2000), (PadControl.X, 0x4000), (PadControl.Y, 0x8000),
        (PadControl.LB, 0x0100), (PadControl.RB, 0x0200), (PadControl.LS, 0x0040), (PadControl.RS, 0x0080),
        (PadControl.DPadUp, 0x0001), (PadControl.DPadDown, 0x0002), (PadControl.DPadLeft, 0x0004), (PadControl.DPadRight, 0x0008),
        (PadControl.Start, 0x0010), (PadControl.Back, 0x0020),
    };

    private readonly List<(Border Chip, TextBlock Text, ushort Mask, PadControl Control)> _chips = new();
    private ushort _shown = 0xFFFF;

    public LiveMonitor()
    {
        InitializeComponent();
        foreach (var (control, mask) in PadButtons)
        {
            var text = new TextBlock { FontWeight = FontWeights.SemiBold, FontSize = 12 };
            var chip = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 8, 8),
                MinWidth = 52,
                BorderThickness = new Thickness(1),
                Child = text,
            };
            text.HorizontalAlignment = HorizontalAlignment.Center;
            ButtonChips.Children.Add(chip);
            _chips.Add((chip, text, mask, control));
        }
        Paint(0);
        Relabel();
        DataContextChanged += OnDataContextChanged;
        LocalizationService.LanguageChanged += Relabel;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is MainViewModel oldVm) oldVm.PropertyChanged -= OnVmPropertyChanged;
        if (e.NewValue is MainViewModel newVm)
        {
            newVm.PropertyChanged += OnVmPropertyChanged;
            Paint(newVm.LiveButtons);
            Relabel();
        }
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.LiveButtons) && sender is MainViewModel vm)
            Paint(vm.LiveButtons);
        else if (e.PropertyName == nameof(MainViewModel.PaletteBrand))
            Relabel();
    }

    private void Relabel()
    {
        var brand = (DataContext as MainViewModel)?.PaletteBrand ?? PadBrand.Xbox;
        foreach (var c in _chips) c.Text.Text = ControlText.Name(c.Control, brand);
    }

    private void Paint(ushort buttons)
    {
        if (buttons == _shown) return;
        _shown = buttons;
        var onBg  = (Brush)FindResource("AccentBrush");
        var offBg = (Brush)FindResource("Bg2Brush");
        var offBd = (Brush)FindResource("DividerBrush");
        var offFg = (Brush)FindResource("Fg2Brush");
        foreach (var (chip, text, mask, _) in _chips)
        {
            bool on = (buttons & mask) != 0;
            chip.Background  = on ? onBg : offBg;
            chip.BorderBrush = on ? onBg : offBd;
            text.Foreground  = on ? Brushes.White : offFg;
        }
    }
}
