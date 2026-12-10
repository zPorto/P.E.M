using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using CodKbmBridge.Models;
using CodKbmBridge.Services;
using CodKbmBridge.ViewModels;

namespace CodKbmBridge.Views;

// Picture of one play-through of a macro, drawn from MacroRules.Timeline.
public partial class MacroTimeline : UserControl
{
    private const double LabelWidth = 150, RowHeight = 24, AxisHeight = 22, OpenTail = 40;
    private MacroViewModel? _vm;

    public MacroTimeline()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (_vm is not null) _vm.Changed -= Redraw;
            _vm = e.NewValue as MacroViewModel;
            if (_vm is not null) _vm.Changed += Redraw;
            Redraw();
        };
        SizeChanged += (_, _) => Redraw();
        LocalizationService.LanguageChanged += Redraw;
    }

    public void Redraw()
    {
        Root.Children.Clear();
        var m = _vm?.Model;
        if (m is null) { Height = 40; return; }

        var (bars, total) = MacroRules.Timeline(m.Steps);
        // Played once per press, "until stopped" steps end with the last step.
        if (m.Activation == MacroActivation.OncePerPress)
            bars = bars.ConvertAll(b => b.Open ? b with { Open = false, EndMs = Math.Max(b.EndMs, b.StartMs + 1) } : b);
        int rows = Math.Max(1, bars.Count);
        Height = AxisHeight + rows * RowHeight + 6;
        if (bars.Count == 0)
        {
            Root.Children.Add(Text(Loc.T("S.MacroSum.NoSteps"), 0, 8, "Fg2Brush", 12));
            return;
        }

        bool anyOpen = bars.Exists(b => b.Open);
        double width = Math.Max(100, (ActualWidth > 1 ? ActualWidth : 520) - LabelWidth - 8);
        double usable = anyOpen ? width - OpenTail : width;
        double span = Math.Max(1, total);
        double X(double ms) => LabelWidth + ms / span * usable;

        // time axis
        double step = NiceStep(span / 5);
        var gridBrush = (Brush)FindResource("DividerBrush");
        for (double t = 0; t <= span + 0.5; t += step)
        {
            double x = X(t);
            Root.Children.Add(new Line { X1 = x, Y1 = AxisHeight - 4, X2 = x, Y2 = AxisHeight + rows * RowHeight, Stroke = gridBrush, StrokeThickness = 1 });
            Root.Children.Add(Text(FormatMs(t), x - 20, 0, "Fg2Brush", 10, 40, TextAlignment.Center));
        }

        var brand = App.MainVm?.ActiveProfile?.Brand ?? PadBrand.Xbox;
        for (int i = 0; i < bars.Count; i++)
        {
            var b = bars[i];
            double y = AxisHeight + i * RowHeight + 3;
            Root.Children.Add(Text($"{b.Index + 1}. {MacroViewModel.LaneLabel(b.Step, brand)}", 0, y + 1, "Fg1Brush", 11, LabelWidth - 8));

            double x1 = X(b.StartMs);
            double x2 = b.Open ? LabelWidth + width : Math.Max(x1 + 3, X(b.EndMs));
            var bar = new Rectangle
            {
                Width = Math.Max(3, x2 - x1), Height = RowHeight - 8, RadiusX = 4, RadiusY = 4,
                Fill = (Brush)FindResource(b.Open ? "AccentSoftBrush" : "AccentBrush"),
                ToolTip = b.Open
                    ? Loc.F("S.Timeline.TipOpen", FormatMs(b.StartMs))
                    : Loc.F("S.Timeline.TipTimed", FormatMs(b.StartMs), FormatMs(b.EndMs - b.StartMs)),
            };
            if (b.Open)
            {
                bar.Stroke = (Brush)FindResource("CyanBrush");
                bar.StrokeDashArray = new DoubleCollection { 3, 2 };
                bar.StrokeThickness = 1;
            }
            Canvas.SetLeft(bar, x1);
            Canvas.SetTop(bar, y);
            Root.Children.Add(bar);
            if (b.Open) Root.Children.Add(Text("→ " + Loc.T("S.Timeline.UntilStop"), Math.Max(x1 + 4, LabelWidth + width - 140), y + 1, "CyanBrush", 10, 136, TextAlignment.Right));
        }
    }

    private TextBlock Text(string s, double x, double y, string brush, double size, double width = double.NaN,
                           TextAlignment align = TextAlignment.Left)
    {
        var t = new TextBlock
        {
            Text = s, FontSize = size, Foreground = (Brush)FindResource(brush),
            TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = align,
        };
        if (!double.IsNaN(width)) t.Width = width;
        Canvas.SetLeft(t, x);
        Canvas.SetTop(t, y);
        return t;
    }

    public static string FormatMs(double ms) =>
        ms >= 1000 ? (ms / 1000).ToString("0.##", CultureInfo.InvariantCulture) + " s"
                   : Math.Round(ms).ToString(CultureInfo.InvariantCulture) + " ms";

    // 1, 2, 5 × 10^n
    public static double NiceStep(double raw)
    {
        if (!(raw > 0) || !double.IsFinite(raw)) return 1;
        double p = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double f = raw / p;
        return (f <= 1 ? 1 : f <= 2 ? 2 : f <= 5 ? 5 : 10) * p;
    }
}
