using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.PriceAction;

/// <summary>
/// Fits a least-squares trendline through swing highs and another through swing lows (both
/// against candle index within the input series), and reports a <see cref="PriceChannel"/> only
/// if the two lines are approximately parallel — an upper and lower line that diverge or converge
/// sharply isn't a channel, it's two unrelated trendlines that happen to both exist.
/// </summary>
public static class ChannelDetector
{
    public static PriceChannel? Detect(IReadOnlyList<Candle> candles, int swingLookback = 2, decimal parallelTolerancePercent = 15m)
    {
        Guard.AgainstNull(candles, nameof(candles));
        Guard.AgainstNegativeOrZero(swingLookback, nameof(swingLookback));
        Guard.AgainstNegativeOrZero(parallelTolerancePercent, nameof(parallelTolerancePercent));

        if (candles.Count == 0)
        {
            return null;
        }

        IReadOnlyList<SwingPoint> swings = SwingPointDetector.Detect(candles, swingLookback);
        Dictionary<Instant, int> indexByTimestamp = BuildIndexLookup(candles);

        List<(int Index, decimal Price)> highs = [.. swings
            .Where(s => s.Type == SwingPointType.High)
            .Select(s => (indexByTimestamp[s.Timestamp], s.Price))];
        List<(int Index, decimal Price)> lows = [.. swings
            .Where(s => s.Type == SwingPointType.Low)
            .Select(s => (indexByTimestamp[s.Timestamp], s.Price))];

        if (highs.Count < 2 || lows.Count < 2)
        {
            return null;
        }

        (decimal upperSlope, decimal upperIntercept) = FitLine(highs);
        (decimal lowerSlope, decimal lowerIntercept) = FitLine(lows);

        if (!AreApproximatelyParallel(upperSlope, lowerSlope, parallelTolerancePercent))
        {
            return null;
        }

        ChannelDirection direction = upperSlope > 0m && lowerSlope > 0m ? ChannelDirection.Ascending
            : upperSlope < 0m && lowerSlope < 0m ? ChannelDirection.Descending
            : ChannelDirection.Horizontal;

        return new PriceChannel(candles[0].CloseTimeUtc, candles[^1].CloseTimeUtc, upperSlope, upperIntercept, lowerSlope, lowerIntercept, direction);
    }

    private static Dictionary<Instant, int> BuildIndexLookup(IReadOnlyList<Candle> candles)
    {
        Dictionary<Instant, int> map = new(candles.Count);
        for (int i = 0; i < candles.Count; i++)
        {
            map[candles[i].CloseTimeUtc] = i;
        }
        return map;
    }

    /// <summary>Ordinary least squares for y = slope*x + intercept. The denominator is provably
    /// nonzero here: callers only invoke this with at least two points at distinct indices (swing
    /// points never share a candle index for the same type), which guarantees index variance.</summary>
    private static (decimal Slope, decimal Intercept) FitLine(List<(int Index, decimal Price)> points)
    {
        int n = points.Count;
        decimal sumX = 0m, sumY = 0m, sumXY = 0m, sumXX = 0m;

        foreach ((int index, decimal price) in points)
        {
            sumX += index;
            sumY += price;
            sumXY += index * price;
            sumXX += (decimal)index * index;
        }

        decimal denominator = (n * sumXX) - (sumX * sumX);
        decimal slope = ((n * sumXY) - (sumX * sumY)) / denominator;
        decimal intercept = (sumY - (slope * sumX)) / n;

        return (slope, intercept);
    }

    private static bool AreApproximatelyParallel(decimal upperSlope, decimal lowerSlope, decimal tolerancePercent)
    {
        if (upperSlope == 0m && lowerSlope == 0m)
        {
            return true;
        }

        decimal referenceMagnitude = Math.Max(Math.Abs(upperSlope), Math.Abs(lowerSlope));
        return Math.Abs(upperSlope - lowerSlope) / referenceMagnitude <= tolerancePercent / 100m;
    }
}
