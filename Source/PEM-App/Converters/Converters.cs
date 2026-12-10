using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace CodKbmBridge.Converters;

public sealed class BoolToVisibility : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c)
        => (value is bool b && b) ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type t, object? p, CultureInfo c)
        => value is Visibility v && v == Visibility.Visible;
}

public sealed class InverseBool : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c)
        => value is bool b ? !b : true;
    public object ConvertBack(object value, Type t, object? p, CultureInfo c)
        => value is bool b ? !b : true;
}

public sealed class ConflictBrush : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c)
        => (value is bool b && b)
            ? (Brush)Application.Current.Resources["DangerBrush"]
            : (Brush)Application.Current.Resources["Fg1Brush"];
    public object ConvertBack(object v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

public sealed class ArmedBrush : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c)
        => (value is bool b && b)
            ? (Brush)Application.Current.Resources["CyanBrush"]
            : (Brush)Application.Current.Resources["Fg1Brush"];
    public object ConvertBack(object v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

public sealed class ArmedBgBrush : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c)
    {
        if (value is bool b && b)
            return (Brush)Application.Current.Resources["AccentGradient"];
        return new SolidColorBrush(Color.FromRgb(0x1A, 0x20, 0x30));
    }
    public object ConvertBack(object v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

public sealed class ArmedDotBrush : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c)
        => (value is bool b && b) ? Brushes.White
            : (Brush)Application.Current.Resources["Fg2Brush"];
    public object ConvertBack(object v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

public sealed class ArmedTextBrush : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c)
        => (value is bool b && b) ? Brushes.White
            : (Brush)Application.Current.Resources["Fg1Brush"];
    public object ConvertBack(object v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

public sealed class StickToOffset : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c)
    {
        short v = value is short s ? s : (short)0;
        double n = v / 32767.0;
        return 100.0 + n * 90;
    }
    public object ConvertBack(object v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

public sealed class TriggerToPct : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c)
        => value is byte b ? $"{(int)Math.Round(b / 2.55):D3}%" : "000%";
    public object ConvertBack(object v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

// Stick axis (-32768..32767) to a pixel offset. Parameter = radius in px;
// a negative radius flips the axis (stick-up is +Y, screen-up is -Y).
public sealed class StickToPixels : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c)
    {
        double n = value is short s ? s / 32767.0 : 0.0;
        double r = p is string str && double.TryParse(str, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0.0;
        return Math.Clamp(n, -1.0, 1.0) * r;
    }
    public object ConvertBack(object v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

// String-equality converter used for nav radio buttons and the tab host.
// Returns bool for bool targets, Visible/Collapsed for Visibility targets.
public sealed class StringEqConv : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c)
    {
        bool eq = value is string s && p is string par && s == par;
        if (t == typeof(Visibility)) return eq ? Visibility.Visible : Visibility.Collapsed;
        return eq;
    }
    public object ConvertBack(object value, Type t, object? p, CultureInfo c)
        => (value is bool b && b && p is string par) ? par : Binding.DoNothing;
}

// Sensitivity <-> position on the Aim page slider (log scale: equal distance = equal %).
public sealed class SensitivityToSlider : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c)
        => value is double d ? Mapping.SensitivityScale.ToSlider(d) : Mapping.SensitivityScale.ToSlider(Mapping.SensitivityScale.Default);
    public object ConvertBack(object value, Type t, object? p, CultureInfo c)
        => value is double x ? Mapping.SensitivityScale.FromSlider(x) : Binding.DoNothing;
}

// Sensitivity <-> its text box, with exactly the digits P.E.M keeps.
public sealed class SensitivityText : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c)
        => value is double d ? Mapping.SensitivityScale.Format(d, c) : "";
    public object ConvertBack(object value, Type t, object? p, CultureInfo c)
        => Mapping.SensitivityScale.TryParse(value as string, c, out var d) && d > 0
            ? Mapping.SensitivityScale.Clean(d)
            : Binding.DoNothing;
}
