using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>
/// The cumulative volume-weighted average of typical price ((high+low+close)/3) across the entire
/// candle series given — the standard "anchored" VWAP. A caller wanting a session VWAP passes only
/// that session's candles; this indicator has no notion of a trading-session boundary of its own.
/// Bars before any volume has traded (cumulative volume still zero) are skipped, since VWAP is
/// undefined with a zero denominator.
/// </summary>
public static class VolumeWeightedAveragePrice
{
    public static IReadOnlyList<IndicatorPoint> Calculate(IReadOnlyList<Candle> candles)
    {
        Guard.AgainstNull(candles, nameof(candles));

        List<IndicatorPoint> result = [];
        decimal cumulativePriceVolume = 0m;
        decimal cumulativeVolume = 0m;

        foreach (Candle candle in candles)
        {
            decimal typicalPrice = (candle.High + candle.Low + candle.Close) / 3m;
            cumulativePriceVolume += typicalPrice * candle.Volume;
            cumulativeVolume += candle.Volume;

            if (cumulativeVolume > 0m)
            {
                result.Add(new IndicatorPoint(candle.CloseTimeUtc, cumulativePriceVolume / cumulativeVolume));
            }
        }

        return result;
    }
}
