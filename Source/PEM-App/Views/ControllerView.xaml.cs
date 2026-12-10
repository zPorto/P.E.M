using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CodKbmBridge.Models;
using CodKbmBridge.Services;
using CodKbmBridge.ViewModels;

namespace CodKbmBridge.Views;

// The main page: a photo of the chosen controller with a clickable area on every
// button. Hover shows the keys, click opens the key list editor.
public partial class ControllerView : UserControl
{
    // Hotspot centers and radii in the photo's own pixels (Assets/controller-*.png).
    private sealed record Spot(string Group, double X, double Y, double R);

    private sealed record Layout(string Image, double Width, double Height, Spot[] Spots);

    private static readonly Layout Xbox = new("controller-xbox.png", 1400, 1286, new[]
    {
        new Spot("Y", 905, 135, 44), new Spot("B", 1022, 205, 44), new Spot("X", 862, 248, 44), new Spot("A", 987, 312, 44),
        new Spot("LeftStick", 305, 410, 100), new Spot("RightStick", 880, 450, 105),
        new Spot("DPadUp", 535, 530, 34), new Spot("DPadRight", 630, 555, 34),
        new Spot("DPadDown", 590, 655, 34), new Spot("DPadLeft", 490, 595, 34),
        new Spot("Back", 540, 350, 32), new Spot("Start", 715, 285, 32),
    });

    private static readonly Layout PlayStation = new("controller-playstation.png", 1400, 1156, new[]
    {
        new Spot("Y", 1272, 330, 46), new Spot("X", 1145, 362, 46), new Spot("B", 1335, 440, 46), new Spot("A", 1205, 470, 46),
        new Spot("LeftStick", 580, 285, 85), new Spot("RightStick", 985, 435, 90),
        new Spot("DPadUp", 502, 68, 40), new Spot("DPadLeft", 408, 98, 40),
        new Spot("DPadRight", 528, 130, 40), new Spot("DPadDown", 440, 160, 40),
        new Spot("Back", 620, 62, 26), new Spot("Start", 1180, 268, 26),
    });

    private static readonly Dictionary<string, BitmapImage> ImageCache = new();

    private readonly Dictionary<string, Button> _buttons = new();
    private PadBrand? _shownBrand;

    public ControllerView()
    {
        InitializeComponent();
        ChipLT.Tag = Off; ChipLB.Tag = Off; ChipRT.Tag = Off; ChipRB.Tag = Off;
        ChipLT.DataContext = "LT"; ChipLB.DataContext = "LB"; ChipRT.DataContext = "RT"; ChipRB.DataContext = "RB";
        DataContextChanged += OnDataContextChanged;
        LocalizationService.LanguageChanged += RefreshChips;
    }

    private MainViewModel? Vm => DataContext as MainViewModel;

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is MainViewModel o) { o.PropertyChanged -= OnVmChanged; o.ControlRows.CollectionChanged -= OnRowsChanged; }
        if (e.NewValue is MainViewModel n)
        {
            n.PropertyChanged += OnVmChanged;
            n.ControlRows.CollectionChanged += OnRowsChanged;
            ShowBrand(n.PaletteBrand);
        }
    }

    // Chip DataContext is a string group key, not the view model; bindings inside chips are not used.
    private string GroupOf(object sender) =>
        sender is Button b ? b.DataContext as string ?? "" : "";

    private void OnRowsChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) => RefreshChips();

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (Vm is null) return;
        if (e.PropertyName == nameof(MainViewModel.PaletteBrand)) ShowBrand(Vm.PaletteBrand);
        else if (e.PropertyName?.StartsWith("Live", StringComparison.Ordinal) == true) ShowLive(Vm);
    }

    private void ShowBrand(PadBrand brand)
    {
        if (_shownBrand == brand) { RefreshChips(); return; }
        _shownBrand = brand;
        var layout = brand == PadBrand.PlayStation ? PlayStation : Xbox;

        PadImage.Source = LoadImage(layout.Image);
        Stage.Width = layout.Width;
        Stage.Height = layout.Height;
        PadImage.Width = layout.Width;
        PadImage.Height = layout.Height;

        HotspotLayer.Children.Clear();
        _buttons.Clear();
        foreach (var s in layout.Spots)
        {
            var b = new Button
            {
                Style = (Style)FindResource("ControllerHotspot"),
                Width = s.R * 2,
                Height = s.R * 2,
                Tag = Off,
                DataContext = s.Group,
                ToolTip = "",
            };
            Canvas.SetLeft(b, s.X - s.R);
            Canvas.SetTop(b, s.Y - s.R);
            b.Click += Hotspot_Click;
            b.ToolTipOpening += Hotspot_ToolTipOpening;
            HotspotLayer.Children.Add(b);
            _buttons[s.Group] = b;
        }
        RefreshChips();
    }

    private static BitmapImage LoadImage(string file)
    {
        if (ImageCache.TryGetValue(file, out var img)) return img;
        img = new BitmapImage();
        img.BeginInit();
        img.UriSource = new Uri($"pack://application:,,,/Assets/{file}");
        img.CacheOption = BitmapCacheOption.OnLoad;
        img.EndInit();
        img.Freeze();
        ImageCache[file] = img;
        return img;
    }

    private void RefreshChips()
    {
        var vm = Vm;
        if (vm?.ActiveProfile is null) return;
        var brand = vm.ActiveProfile.Brand;
        var p = vm.ActiveProfile.Model;
        void Chip(TextBlock name, TextBlock keys, PadControl c)
        {
            name.Text = ControlText.Name(c, brand);
            keys.Text = ControlText.Keys(p, c, brand);
        }
        Chip(ChipLTName, ChipLTKeys, PadControl.LT);
        Chip(ChipLBName, ChipLBKeys, PadControl.LB);
        Chip(ChipRTName, ChipRTKeys, PadControl.RT);
        Chip(ChipRBName, ChipRBKeys, PadControl.RB);
    }

    private void Hotspot_Click(object sender, RoutedEventArgs e)
    {
        var group = GroupOf(sender);
        if (group.Length > 0) Vm?.OpenBindEditor(group);
    }


    // Tooltip is rebuilt every time so it always shows the current keys and language.
    private void Hotspot_ToolTipOpening(object sender, ToolTipEventArgs e)
    {
        var vm = Vm;
        if (vm?.ActiveProfile is null || sender is not Button b) return;
        var group = GroupOf(sender);
        var brand = vm.ActiveProfile.Brand;
        var p = vm.ActiveProfile.Model;

        var panel = new StackPanel { MaxWidth = 320 };
        panel.Children.Add(new TextBlock
        {
            Text = ControlText.GroupTitle(group, brand), FontWeight = FontWeights.Bold, FontSize = 14,
            Foreground = (Brush)FindResource("Fg0Brush"),
        });

        foreach (var c in ControlText.Group(group))
        {
            var role = ControlText.Role(c);
            var line = new TextBlock { Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap, Foreground = (Brush)FindResource("Fg1Brush") };
            if (ControlText.Group(group).Length > 1)
                line.Inlines.Add(new System.Windows.Documents.Run(ControlText.Name(c, brand) + ": ") { FontWeight = FontWeights.SemiBold });
            line.Inlines.Add(new System.Windows.Documents.Run(ControlText.Keys(p, c, brand)) { Foreground = (Brush)FindResource("CyanBrush") });
            panel.Children.Add(line);
            if (role.Length > 0 && ControlText.Group(group).Length == 1)
                panel.Children.Add(new TextBlock
                {
                    Text = Loc.F("S.BindEdit.RoleLine", role), TextWrapping = TextWrapping.Wrap,
                    Foreground = (Brush)FindResource("Fg2Brush"), Margin = new Thickness(0, 4, 0, 0), FontSize = 11,
                });
        }
        panel.Children.Add(new TextBlock
        {
            Text = Loc.T("S.Controller.ClickToEdit"), Margin = new Thickness(0, 8, 0, 0),
            Foreground = (Brush)FindResource("Fg2Brush"), FontSize = 11, FontStyle = FontStyles.Italic,
        });
        b.ToolTip = panel;
    }

    // Light up whatever the virtual controller is pressing right now.
    private void ShowLive(MainViewModel vm)
    {
        ushort btn = vm.LiveButtons;
        void Set(string group, bool on) { if (_buttons.TryGetValue(group, out var b) && !Equals(b.Tag, Flag(on))) b.Tag = Flag(on); }
        Set("A", (btn & 0x1000) != 0);
        Set("B", (btn & 0x2000) != 0);
        Set("X", (btn & 0x4000) != 0);
        Set("Y", (btn & 0x8000) != 0);
        Set("DPadUp", (btn & 0x0001) != 0);
        Set("DPadDown", (btn & 0x0002) != 0);
        Set("DPadLeft", (btn & 0x0004) != 0);
        Set("DPadRight", (btn & 0x0008) != 0);
        Set("Start", (btn & 0x0010) != 0);
        Set("Back", (btn & 0x0020) != 0);
        Set("LeftStick",  (btn & 0x0040) != 0 || Magnitude(vm.LiveLeftX, vm.LiveLeftY) > 0.25);
        Set("RightStick", (btn & 0x0080) != 0 || Magnitude(vm.LiveRightX, vm.LiveRightY) > 0.25);

        void Chip(Button b, bool on) { if (!Equals(b.Tag, Flag(on))) b.Tag = Flag(on); }
        Chip(ChipLB, (btn & 0x0100) != 0);
        Chip(ChipRB, (btn & 0x0200) != 0);
        Chip(ChipLT, vm.LiveLT > 0);
        Chip(ChipRT, vm.LiveRT > 0);
    }

    // The hotspot styles trigger on Tag == "True" (a string, as XAML writes it).
    private const string On = "True", Off = "False";
    private static string Flag(bool on) => on ? On : Off;

    private static double Magnitude(short x, short y) => Math.Sqrt((double)x * x + (double)y * y) / 32767.0;
}
