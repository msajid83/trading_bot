using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>
/// Welles Wilder's smoothing method: the recursive averaging technique behind RSI's average
/// gain/loss, ATR, and ADX's directional-movement smoothing. Seeded by the simple average of the
/// first <c>period</c> values, then each subsequent value is blended in at weight 1/period —
/// equivalent to an EMA with that specific multiplier, but conventionally given its own name in
/// technical-analysis literature since Wilder introduced it independently of the classic EMA.
/// </summary>
public static class WilderSmoothing
{
    public static IReadOnlyList<IndicatorPoint> Calculate(IReadOnlyList<IndicatorPoint> series, int period)
    {
        Guard.AgainstNull(series, nameof(series));
        Guard.AgainstNegativeOrZero(period, nameof(period));

        return RecursiveSmoothing.Calculate(series, period, 1m / period);
    }
}
