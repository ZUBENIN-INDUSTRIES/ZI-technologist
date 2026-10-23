using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace ZiTech.App.UI;

/// <summary>bool → Visibility; ConverterParameter="Invert" инвертирует.</summary>
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c)
    {
        var b = value is true;
        if (p as string == "Invert") b = !b;
        return b ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}
