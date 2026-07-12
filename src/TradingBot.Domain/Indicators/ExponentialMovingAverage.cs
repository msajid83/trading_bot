using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>A moving average that weights recent prices more heavily than older ones, seeded by a
/// simple average of the first <c>period</c> values.</summary>
public static class ExponentialMovingAverage
{
    public static IReadOnlyList<IndicatorPoint> Calculate(IReadOnlyList<Candle> candles, int period)
    {
        Guard.AgainstNull(candles, nameof(candles));

        return CalculateFromValues(PriceSeries.Close(candles), period);
    }

    public static IReadOnlyList<IndicatorPoint> CalculateFromValues(IReadOnlyList<IndicatorPoint> series, int period)
    {
        Guard.AgainstNull(series, nameof(series));
        Guard.AgainstNegativeOrZero(period, nameof(period));

        decimal multiplier = 2m / (period + 1);
        return RecursiveSmoothing.Calculate(series, period, multiplier);
    }
}
