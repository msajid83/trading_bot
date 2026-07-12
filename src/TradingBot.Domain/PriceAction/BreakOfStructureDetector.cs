using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.PriceAction;

/// <summary>
/// Detects a candle's close breaking beyond the most recently <em>confirmed</em> swing high
/// (bullish) or swing low (bearish). "Confirmed" matters: <see cref="SwingPointDetector"/>
/// computed over a whole static series will happily report a swing at index <c>i</c> using
/// candles from <em>after</em> index <c>i</c> — using that swing to evaluate a break at some
/// candle before index <c>i + lookback</c> would be look-ahead bias, using information a live
/// system couldn't have had yet. This detector accounts for that: a swing only becomes eligible
/// to be broken starting at the candle index where it would first have been knowable
/// (<c>swing's own index + lookback</c>), exactly matching how a live feed consuming
/// already-closed candles would experience it.
/// </summary>
public static class BreakOfStructureDetector
{
    public static IReadOnlyList<StructureBreak> Detect(IReadOnlyList<Candle> candles, int lookback = 2)
    {
        Guard.AgainstNull(candles, nameof(candles));
        Guard.AgainstNegativeOrZero(lookback, nameof(lookback));

        IReadOnlyList<SwingPoint> swings = SwingPointDetector.Detect(candles, lookback);
        Dictionary<Instant, int> indexByTimestamp = BuildIndexLookup(candles);

        List<(SwingPoint Swing, int ConfirmedAtIndex)> confirmedSwings = [.. swings
            .Select(s => (Swing: s, ConfirmedAtIndex: indexByTimestamp[s.Timestamp] + lookback))
            .OrderBy(x => x.ConfirmedAtIndex)];

        List<StructureBreak> result = [];
        decimal? lastSwingHigh = null;
        decimal? lastSwingLow = null;
        int nextSwingIndex = 0;

        for (int k = 0; k < candles.Count; k++)
        {
            while (nextSwingIndex < confirmedSwings.Count && confirmedSwings[nextSwingIndex].ConfirmedAtIndex <= k)
            {
                SwingPoint swing = confirmedSwings[nextSwingIndex].Swing;

                if (swing.Type == SwingPointType.High)
                {
                    lastSwingHigh = swing.Price;
                }
                else
                {
                    lastSwingLow = swing.Price;
                }

                nextSwingIndex++;
            }

            if (lastSwingHigh is { } high && candles[k].Close > high)
            {
                result.Add(new StructureBreak(candles[k].CloseTimeUtc, candles[k].Close, high, BreakOfStructureDirection.Bullish));
                lastSwingHigh = null; // consumed - the next break needs a fresh confirmed swing high
            }

            if (lastSwingLow is { } low && candles[k].Close < low)
            {
                result.Add(new StructureBreak(candles[k].CloseTimeUtc, candles[k].Close, low, BreakOfStructureDirection.Bearish));
                lastSwingLow = null;
            }
        }

        return result;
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
}
