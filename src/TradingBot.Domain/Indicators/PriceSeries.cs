using TradingBot.Domain.Candles;

namespace TradingBot.Domain.Indicators;

/// <summary>
/// Pure transforms from a candle series into the timestamped decimal series individual
/// calculators operate on. Shared so every indicator that needs, e.g., true range (ATR and ADX
/// both do) computes it identically rather than each reimplementing the same formula.
/// </summary>
public static class PriceSeries
{
    public static List<IndicatorPoint> Close(IReadOnlyList<Candle> candles) =>
        [.. candles.Select(c => new IndicatorPoint(c.CloseTimeUtc, c.Close))];

    public static List<IndicatorPoint> TypicalPrice(IReadOnlyList<Candle> candles) =>
        [.. candles.Select(c => new IndicatorPoint(c.CloseTimeUtc, (c.High + c.Low + c.Close) / 3m))];

    /// <summary>Wilder's True Range: the greatest of the current bar's own range and its gaps
    /// against the previous bar's close. The first bar has no previous close, so its true range is
    /// simply its own high-low range.</summary>
    public static List<IndicatorPoint> TrueRange(IReadOnlyList<Candle> candles)
    {
        List<IndicatorPoint> result = new(candles.Count);

        for (int i = 0; i < candles.Count; i++)
        {
            Candle candle = candles[i];
            decimal trueRange;

            if (i == 0)
            {
                trueRange = candle.High - candle.Low;
            }
            else
            {
                decimal previousClose = candles[i - 1].Close;
                trueRange = Math.Max(candle.High - candle.Low, Math.Max(Math.Abs(candle.High - previousClose), Math.Abs(candle.Low - previousClose)));
            }

            result.Add(new IndicatorPoint(candle.CloseTimeUtc, trueRange));
        }

        return result;
    }
}
