using System.Globalization;
using System.Windows.Data;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;

namespace TradingBot.Desktop.Charting;

/// <summary>Maps <see cref="CandleShape.IsBullish"/> to a fill color for the chart canvas — pure
/// WPF binding plumbing, not business logic.</summary>
public sealed class BullishToBrushConverter : IValueConverter
{
    private static readonly Brush Bullish = Brushes.SeaGreen;
    private static readonly Brush Bearish = Brushes.Firebrick;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? Bullish : Bearish;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
