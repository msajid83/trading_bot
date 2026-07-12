using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>A simple-moving-average basis line with bands offset by a configured multiple of the
/// rolling population standard deviation of closing price.</summary>
public static class BollingerBands
{
    public static IReadOnlyList<BollingerBandsPoint> Calculate(IReadOnlyList<Candle> candles, int period = 20, decimal standardDeviations = 2m)
    {
        Guard.AgainstNull(candles, nameof(candles));
        Guard.AgainstNegativeOrZero(period, nameof(period));
        Guard.AgainstNegativeOrZero(standardDeviations, nameof(standardDeviations));

        List<IndicatorPoint> closes = PriceSeries.Close(candles);
        List<BollingerBandsPoint> result = [];

        for (int i = period - 1; i < closes.Count; i++)
        {
            decimal sum = 0m;
            for (int j = i - period + 1; j <= i; j++)
            {
                sum += closes[j].Value;
            }
            decimal mean = sum / period;

            decimal sumSquaredDeviations = 0m;
            for (int j = i - period + 1; j <= i; j++)
            {
                decimal deviation = closes[j].Value - mean;
                sumSquaredDeviations += deviation * deviation;
            }
            decimal standardDeviation = Sqrt(sumSquaredDeviations / period);

            decimal offset = standardDeviation * standardDeviations;
            result.Add(new BollingerBandsPoint(closes[i].Timestamp, mean + offset, mean, mean - offset));
        }

        return result;
    }

    /// <summary>Newton-Raphson square root for <see langword="decimal"/> — .NET has no built-in
    /// decimal Sqrt. Seeded from a <see langword="double"/> approximation (fast, close enough to
    /// converge in a handful of iterations) and then refined entirely in decimal arithmetic so the
    /// final result carries decimal precision rather than double's.</summary>
    private static decimal Sqrt(decimal value)
    {
        if (value == 0m)
        {
            return 0m;
        }

        decimal guess = (decimal)Math.Sqrt((double)value);
        for (int i = 0; i < 8; i++)
        {
            guess = (guess + (value / guess)) / 2m;
        }

        return guess;
    }
}
