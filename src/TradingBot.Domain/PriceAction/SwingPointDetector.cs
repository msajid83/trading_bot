using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.PriceAction;

/// <summary>
/// Fractal swing-point detection: a candle at index <c>i</c> is a swing high if its high is
/// strictly greater than every candle's high within <c>lookback</c> bars on both sides, and
/// symmetrically for a swing low. A swing point is only knowable once both its left and right
/// windows exist — the candle at index <c>i</c> can't be confirmed as a swing until
/// <c>i + lookback</c> candles have arrived. Callers needing to avoid look-ahead bias (e.g.
/// <see cref="BreakOfStructureDetector"/>) must account for that confirmation lag themselves;
/// this method, given a static candle series, reports every swing regardless of when it would
/// have become knowable in a live feed.
/// </summary>
public static class SwingPointDetector
{
    public static IReadOnlyList<SwingPoint> Detect(IReadOnlyList<Candle> candles, int lookback = 2)
    {
        Guard.AgainstNull(candles, nameof(candles));
        Guard.AgainstNegativeOrZero(lookback, nameof(lookback));

        List<SwingPoint> result = [];

        for (int i = lookback; i < candles.Count - lookback; i++)
        {
            bool isSwingHigh = true;
            bool isSwingLow = true;

            for (int j = i - lookback; j <= i + lookback; j++)
            {
                if (j == i)
                {
                    continue;
                }

                if (candles[j].High >= candles[i].High)
                {
                    isSwingHigh = false;
                }

                if (candles[j].Low <= candles[i].Low)
                {
                    isSwingLow = false;
                }
            }

            if (isSwingHigh)
            {
                result.Add(new SwingPoint(candles[i].CloseTimeUtc, candles[i].High, SwingPointType.High));
            }

            if (isSwingLow)
            {
                result.Add(new SwingPoint(candles[i].CloseTimeUtc, candles[i].Low, SwingPointType.Low));
            }
        }

        return result;
    }
}
