using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.PriceAction;

/// <summary>
/// Detects candles whose close crosses a given price level (a support/resistance level, a channel
/// boundary, or any other level a caller supplies), then looks forward up to
/// <c>confirmationCandles</c> bars to classify the break as confirmed (price never closed back on
/// the original side within the window) or a false breakout (it did). A breakout at or near the
/// end of the given series, with fewer than <c>confirmationCandles</c> bars of trailing data
/// available, defaults to confirmed — there is no evidence of a reversal yet, not proof one won't
/// happen once more data arrives.
/// </summary>
public static class BreakoutDetector
{
    public static IReadOnlyList<BreakoutSignal> Detect(IReadOnlyList<Candle> candles, decimal level, int confirmationCandles = 3)
    {
        Guard.AgainstNull(candles, nameof(candles));
        Guard.AgainstNegativeOrZero(confirmationCandles, nameof(confirmationCandles));

        List<BreakoutSignal> result = [];
        bool? wasAbove = null;

        for (int i = 0; i < candles.Count; i++)
        {
            bool isAbove = candles[i].Close > level;
            bool isBelow = candles[i].Close < level;

            if (wasAbove is { } previouslyAbove)
            {
                bool crossedUp = !previouslyAbove && isAbove;
                bool crossedDown = previouslyAbove && isBelow;

                if (crossedUp || crossedDown)
                {
                    BreakoutDirection direction = crossedUp ? BreakoutDirection.Upward : BreakoutDirection.Downward;
                    (bool isConfirmed, Instant checkedTimestamp) = EvaluateConfirmation(candles, i, level, direction, confirmationCandles);
                    result.Add(new BreakoutSignal(candles[i].CloseTimeUtc, level, candles[i].Close, direction, isConfirmed, checkedTimestamp));
                }
            }

            // A close exactly at the level doesn't change the tracked side, avoiding a spurious
            // re-crossing being reported the moment price merely touches the level again.
            if (isAbove)
            {
                wasAbove = true;
            }
            else if (isBelow)
            {
                wasAbove = false;
            }
        }

        return result;
    }

    private static (bool IsConfirmed, Instant Timestamp) EvaluateConfirmation(
        IReadOnlyList<Candle> candles, int breakoutIndex, decimal level, BreakoutDirection direction, int confirmationCandles)
    {
        int lastIndex = Math.Min(breakoutIndex + confirmationCandles, candles.Count - 1);

        for (int i = breakoutIndex + 1; i <= lastIndex; i++)
        {
            bool reversedBack = direction == BreakoutDirection.Upward ? candles[i].Close < level : candles[i].Close > level;
            if (reversedBack)
            {
                return (false, candles[i].CloseTimeUtc);
            }
        }

        return (true, candles[lastIndex].CloseTimeUtc);
    }
}
