using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>Wilder's Relative Strength Index: a bounded 0-100 momentum oscillator derived from the
/// ratio of Wilder-smoothed average gains to average losses over the lookback period.</summary>
public static class RelativeStrengthIndex
{
    public static IReadOnlyList<IndicatorPoint> Calculate(IReadOnlyList<Candle> candles, int period = 14)
    {
        Guard.AgainstNull(candles, nameof(candles));
        Guard.AgainstNegativeOrZero(period, nameof(period));

        if (candles.Count < 2)
        {
            return [];
        }

        List<IndicatorPoint> gains = new(candles.Count - 1);
        List<IndicatorPoint> losses = new(candles.Count - 1);

        for (int i = 1; i < candles.Count; i++)
        {
            decimal change = candles[i].Close - candles[i - 1].Close;
            gains.Add(new IndicatorPoint(candles[i].CloseTimeUtc, Math.Max(change, 0m)));
            losses.Add(new IndicatorPoint(candles[i].CloseTimeUtc, Math.Max(-change, 0m)));
        }

        IReadOnlyList<IndicatorPoint> averageGains = WilderSmoothing.Calculate(gains, period);
        IReadOnlyList<IndicatorPoint> averageLosses = WilderSmoothing.Calculate(losses, period);

        // Gains and losses are the same length and share identical timestamps by construction, so
        // Wilder-smoothing both with the same period yields index-aligned results — no join needed.
        List<IndicatorPoint> result = new(averageGains.Count);
        for (int i = 0; i < averageGains.Count; i++)
        {
            decimal averageGain = averageGains[i].Value;
            decimal averageLoss = averageLosses[i].Value;

            // No losses in the window means the price never fell — the maximal reading, 100,
            // regardless of whether there were any gains either (a perfectly flat window).
            decimal rsi = averageLoss == 0m
                ? 100m
                : 100m - (100m / (1m + (averageGain / averageLoss)));

            result.Add(new IndicatorPoint(averageGains[i].Timestamp, rsi));
        }

        return result;
    }
}
