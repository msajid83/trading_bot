using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>Wilder's Average True Range: a Wilder-smoothed moving average of the true range,
/// measuring volatility without regard to direction.</summary>
public static class AverageTrueRange
{
    public static IReadOnlyList<IndicatorPoint> Calculate(IReadOnlyList<Candle> candles, int period = 14)
    {
        Guard.AgainstNull(candles, nameof(candles));
        Guard.AgainstNegativeOrZero(period, nameof(period));

        return WilderSmoothing.Calculate(PriceSeries.TrueRange(candles), period);
    }
}
