using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using CodKbmBridge.Models;

namespace CodKbmBridge.Views;

public partial class CurveEditor : UserControl
{
    private Polyline? _poly;
    private readonly List<Ellipse> _handles = new();
    private readonly List<Line> _grid = new();
    private int _dragIndex = -1;
    private const double HandleSize = 12;

    // Drawing area follows the canvas size; fall back to a sane size before first layout.
    private double W => Root.ActualWidth  > 1 ? Root.ActualWidth  : 400;
    private double H => Root.ActualHeight > 1 ? Root.ActualHeight : 200;

    public CurveEditor()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Rebuild();
        Root.SizeChanged += (_, _) => Layout();
    }

    private Curve? C => DataContext as Curve;

    // Raised after a point was dragged (the page saves the profile).
    public event Action? Changed;

    public void Reload() => Rebuild();

    private void Rebuild()
    {
        if (_poly is not null) Root.Children.Remove(_poly);
        foreach (var h in _handles) Root.Children.Remove(h);
        _handles.Clear();

        if (C is null) return;

        _poly = new Polyline
        {
            Stroke = (Brush)FindResource("AccentGradient"),
            StrokeThickness = 2.5,
            StrokeLineJoin = PenLineJoin.Round,
        };
        Root.Children.Add(_poly);
        foreach (var _ in C.Points)
        {
            var e = new Ellipse
            {
                Width = HandleSize, Height = HandleSize,
                Fill = Brushes.White,
                Stroke = (Brush)FindResource("AccentBrush"),
                StrokeThickness = 3,
            };
            _handles.Add(e);
            Root.Children.Add(e);
        }
        Layout();
    }

    private void LayoutGrid()
    {
        foreach (var l in _grid) Root.Children.Remove(l);
        _grid.Clear();

        var gridBrush = (Brush)FindResource("DividerBrush");
        for (int i = 0; i <= 4; i++)
        {
            double fx = W * i / 4, fy = H * i / 4;
            _grid.Add(new Line { X1 = fx, Y1 = 0, X2 = fx, Y2 = H, Stroke = gridBrush, StrokeThickness = 1 });
            _grid.Add(new Line { X1 = 0, Y1 = fy, X2 = W, Y2 = fy, Stroke = gridBrush, StrokeThickness = 1 });
        }
        _grid.Add(new Line
        {
            X1 = 0, Y1 = H, X2 = W, Y2 = 0,
            Stroke = (Brush)FindResource("Fg2Brush"), StrokeThickness = 1,
            StrokeDashArray = new DoubleCollection { 3, 4 },
        });
        for (int i = 0; i < _grid.Count; i++) Root.Children.Insert(i, _grid[i]);
    }

    private void Layout()
    {
        LayoutGrid();
        if (_poly is null || C is null) return;
        _poly.Points.Clear();
        for (int i = 0; i < C.Points.Count; i++)
        {
            var cp = C.Points[i];
            var p = new Point(cp.X * W, (1 - cp.Y) * H);
            _poly.Points.Add(p);
            Canvas.SetLeft(_handles[i], p.X - HandleSize / 2);
            Canvas.SetTop (_handles[i], p.Y - HandleSize / 2);
        }
    }

    private void Root_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (C is null) return;
        var p = e.GetPosition(Root);
        double best = double.PositiveInfinity;
        int idx = -1;
        for (int i = 0; i < C.Points.Count; i++)
        {
            var cp = C.Points[i];
            double dx = p.X - cp.X * W;
            double dy = p.Y - (1 - cp.Y) * H;
            double d = dx * dx + dy * dy;
            if (d < best) { best = d; idx = i; }
        }
        if (best < 400)
        {
            _dragIndex = idx;
            Root.CaptureMouse();
        }
    }

    private void Root_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragIndex < 0 || C is null) return;
        var p = e.GetPosition(Root);
        double x = Math.Clamp(p.X / W, 0, 1);
        double y = Math.Clamp(1 - p.Y / H, 0, 1);
        // Endpoints keep their X.
        if (_dragIndex == 0) x = 0;
        if (_dragIndex == C.Points.Count - 1) x = 1;
        // Inner points stay between their neighbours so the order never flips mid-drag.
        // Neighbours can be closer than 0.02 (dense curves near zero): the gap shrinks with them.
        if (_dragIndex > 0 && _dragIndex < C.Points.Count - 1)
        {
            double prev = C.Points[_dragIndex - 1].X, next = C.Points[_dragIndex + 1].X;
            double gap = Math.Min(0.01, Math.Max(0, next - prev) / 3);
            x = Math.Clamp(x, prev + gap, Math.Max(prev + gap, next - gap));
        }
        C.Points[_dragIndex].X = x;
        C.Points[_dragIndex].Y = y;
        C.Commit();
        Layout();
        Changed?.Invoke();
    }

    private void Root_MouseUp(object sender, MouseButtonEventArgs e)
    {
        _dragIndex = -1;
        Root.ReleaseMouseCapture();
    }
}
