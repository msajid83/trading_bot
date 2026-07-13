using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace TradingBot.Desktop.Converters;

/// <summary>Hides the performance-report panel until a report has actually been generated —
/// pure WPF binding plumbing, not business logic.</summary>
public sealed class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is null ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
