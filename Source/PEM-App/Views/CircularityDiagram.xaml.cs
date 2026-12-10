using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using CodKbmBridge.ViewModels;

namespace CodKbmBridge.Views;

// Picture of the deadzone settings of the selected profile.
public partial class CircularityDiagram : UserControl
{
    public CircularityDiagram()
    {
        InitializeComponent();
        DataContextChanged += OnDc;
    }

    private void OnDc(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is ProfileViewModel oldVm) oldVm.PropertyChanged -= OnPropChanged;
        if (e.NewValue is ProfileViewModel newVm)
        {
            newVm.PropertyChanged += OnPropChanged;
            Redraw(newVm);
        }
    }

    private void OnPropChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (DataContext is ProfileViewModel vm) Redraw(vm);
    }

    private void Redraw(ProfileViewModel vm)
    {
        double min = System.Math.Clamp(vm.DeadzoneMin, 0, 1) * 90;
        double max = System.Math.Clamp(vm.DeadzoneMax, 0, 1) * 90;
        Place(MinRing, min);
        Place(MaxRing, max);
        Band.Data = new CombinedGeometry(GeometryCombineMode.Exclude,
            new EllipseGeometry(new Point(100, 100), max, max),
            new EllipseGeometry(new Point(100, 100), min, min));
        SquareShape.Visibility = vm.DeadzoneCircular ? Visibility.Collapsed : Visibility.Visible;
    }

    private static void Place(Ellipse e, double r)
    {
        e.Width = e.Height = r * 2;
        Canvas.SetLeft(e, 100 - r);
        Canvas.SetTop(e, 100 - r);
    }
}
