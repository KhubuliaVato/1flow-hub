using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace OneFlowHub.Views;

/// <summary>true → Collapsed, false → Visible.</summary>
public sealed class InvertBoolToVisibility : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>bool → one of two brushes (set TrueBrush / FalseBrush in XAML as colour strings).</summary>
public sealed class BoolToBrush : IValueConverter
{
    public Brush TrueBrush { get; set; } = Brushes.White;
    public Brush FalseBrush { get; set; } = Brushes.White;

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? TrueBrush : FalseBrush;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
