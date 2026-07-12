using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>The unweighted mean of the closing price over a rolling window.</summary>
public static class SimpleMovingAverage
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

        List<IndicatorPoint> result = [];
        decimal windowSum = 0m;

        for (int i = 0; i < series.Count; i++)
        {
            windowSum += series[i].Value;

            if (i >= period)
            {
                windowSum -= series[i - period].Value;
            }

            if (i >= period - 1)
            {
                result.Add(new IndicatorPoint(series[i].Timestamp, windowSum / period));
            }
        }

        return result;
    }
}
