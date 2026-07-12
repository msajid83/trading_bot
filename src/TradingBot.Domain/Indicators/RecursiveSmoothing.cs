namespace TradingBot.Domain.Indicators;

/// <summary>
/// The shared recurrence behind both <see cref="ExponentialMovingAverage"/> and
/// <see cref="WilderSmoothing"/>: seed with the simple average of the first <c>period</c> values,
/// then recursively blend each subsequent value in at the given <c>multiplier</c> weight. The two
/// named indicators differ only in which multiplier they use (2/(period+1) for a classic EMA,
/// 1/period for Wilder's smoothing) — this internal helper exists so that shared recurrence is
/// implemented, and gets its edge cases right, exactly once.
/// </summary>
internal static class RecursiveSmoothing
{
    public static List<IndicatorPoint> Calculate(IReadOnlyList<IndicatorPoint> series, int period, decimal multiplier)
    {
        if (series.Count < period)
        {
            return [];
        }

        List<IndicatorPoint> result = new(series.Count - period + 1);

        decimal seed = 0m;
        for (int i = 0; i < period; i++)
        {
            seed += series[i].Value;
        }
        seed /= period;
        result.Add(new IndicatorPoint(series[period - 1].Timestamp, seed));

        decimal previous = seed;
        for (int i = period; i < series.Count; i++)
        {
            decimal value = ((series[i].Value - previous) * multiplier) + previous;
            result.Add(new IndicatorPoint(series[i].Timestamp, value));
            previous = value;
        }

        return result;
    }
}
