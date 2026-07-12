using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>
/// An EMA middle line with bands offset by a configured multiple of the Average True Range. The
/// EMA and ATR series can have different warm-up lengths depending on the two configured periods,
/// so they are joined by timestamp — only bars where both are already available produce an output
/// point.
/// </summary>
public static class KeltnerChannel
{
    public static IReadOnlyList<KeltnerChannelPoint> Calculate(
        IReadOnlyList<Candle> candles, int emaPeriod = 20, int atrPeriod = 10, decimal atrMultiplier = 2m)
    {
        Guard.AgainstNull(candles, nameof(candles));
        Guard.AgainstNegativeOrZero(emaPeriod, nameof(emaPeriod));
        Guard.AgainstNegativeOrZero(atrPeriod, nameof(atrPeriod));
        Guard.AgainstNegativeOrZero(atrMultiplier, nameof(atrMultiplier));

        IReadOnlyList<IndicatorPoint> ema = ExponentialMovingAverage.Calculate(candles, emaPeriod);
        IReadOnlyList<IndicatorPoint> atr = AverageTrueRange.Calculate(candles, atrPeriod);
        Dictionary<Instant, decimal> atrByTimestamp = atr.ToDictionary(p => p.Timestamp, p => p.Value);

        List<KeltnerChannelPoint> result = [];
        foreach (IndicatorPoint emaPoint in ema)
        {
            if (atrByTimestamp.TryGetValue(emaPoint.Timestamp, out decimal atrValue))
            {
                decimal offset = atrValue * atrMultiplier;
                result.Add(new KeltnerChannelPoint(emaPoint.Timestamp, emaPoint.Value + offset, emaPoint.Value, emaPoint.Value - offset));
            }
        }

        return result;
    }
}
