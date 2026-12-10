using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using CodKbmBridge.Mapping;
using CodKbmBridge.ViewModels;

namespace CodKbmBridge.Views;

// Draws the stick direction for every movement key combination of the selected profile,
// using the same math the controller output uses.
public partial class MovementDiagram : UserControl
{
    private const double C = 110, R = 80;

    public MovementDiagram()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is ProfileViewModel o) o.PropertyChanged -= OnChanged;
            if (e.NewValue is ProfileViewModel n) { n.PropertyChanged += OnChanged; Redraw(); }
        };
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e) => Redraw();

    private void Redraw()
    {
        Root.Children.Clear();
        if (DataContext is not ProfileViewModel vm) return;

        var dim = (Brush)FindResource("Fg2Brush");
        Root.Children.Add(Circle(R, dim, 1, 0.5));
        Root.Children.Add(new Line { X1 = C, Y1 = C - R, X2 = C, Y2 = C + R, Stroke = dim, StrokeThickness = 1, Opacity = 0.3 });
        Root.Children.Add(new Line { X1 = C - R, Y1 = C, X2 = C + R, Y2 = C, Stroke = dim, StrokeThickness = 1, Opacity = 0.3 });

        var combos = new (bool W, bool S, bool A, bool D, string Label, string Brush)[]
        {
            (true,  false, false, false, "W",   "CyanBrush"),
            (true,  false, false, true,  "W+D", "GoodBrush"),
            (true,  false, true,  false, "W+A", "GoodBrush"),
            (false, false, false, true,  "D",   "AccentHiBrush"),
            (false, false, true,  false, "A",   "AccentHiBrush"),
            (false, true,  false, true,  "S+D", "WarnBrush"),
            (false, true,  true,  false, "S+A", "WarnBrush"),
            (false, true,  false, false, "S",   "CyanBrush"),
        };

        foreach (var c in combos)
        {
            var (x, y) = vm.DoubleMovement
                ? AimMath.Movement(c.W, c.S, c.A, c.D, vm.MoveForwardDiagonalDeg, vm.MoveStrafeDeg, vm.MoveBackDiagonalDeg, vm.MoveTiltPercent)
                : AimMath.Digital(c.W, c.S, c.A, c.D);
            var brush = (Brush)FindResource(c.Brush);
            double ex = C + x * R, ey = C - y * R;
            Root.Children.Add(new Line { X1 = C, Y1 = C, X2 = ex, Y2 = ey, Stroke = brush, StrokeThickness = 2.5, StrokeEndLineCap = PenLineCap.Round });
            var dot = new Ellipse { Width = 7, Height = 7, Fill = brush };
            Canvas.SetLeft(dot, ex - 3.5);
            Canvas.SetTop(dot, ey - 3.5);
            Root.Children.Add(dot);

            double len = Math.Sqrt(x * x + y * y);
            double lx = len > 1e-6 ? x / len : 0, ly = len > 1e-6 ? y / len : 0;
            var t = new TextBlock { Text = c.Label, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = brush };
            t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(t, C + lx * (R + 16) - t.DesiredSize.Width / 2);
            Canvas.SetTop(t, C - ly * (R + 16) - t.DesiredSize.Height / 2);
            Root.Children.Add(t);
        }
        Root.Children.Add(Circle(3, dim, 0, 1, fill: dim));
    }

    private static Ellipse Circle(double r, Brush stroke, double thickness, double opacity, Brush? fill = null)
    {
        var e = new Ellipse { Width = r * 2, Height = r * 2, Stroke = stroke, StrokeThickness = thickness, Opacity = opacity, Fill = fill };
        Canvas.SetLeft(e, C - r);
        Canvas.SetTop(e, C - r);
        return e;
    }
}
