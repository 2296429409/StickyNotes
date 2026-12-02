using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace StickyNotes.App.Converters;

/// <summary>true 时占一列，false 时列宽为 0，用来折叠分屏/预览列。</summary>
public sealed class BoolToGridLengthConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true ? new GridLength(1, GridUnitType.Star) : new GridLength(0);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
