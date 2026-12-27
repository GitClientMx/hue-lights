using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace hue_lights;

/// <summary>Toont een element als de waarde waar of niet leeg is, of juist niet met Inverse.</summary>
public sealed class VisibleWhenConverter : IValueConverter
{
    public bool Inverse { get; set; }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true or string { Length: > 0 } != Inverse ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
