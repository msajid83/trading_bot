using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>The highest high and lowest low over a rolling window, with the midpoint between
/// them.</summary>
public static class DonchianChannel
{
    public static IReadOnlyList<DonchianChannelPoint> Calculate(IReadOnlyList<Candle> candles, int period = 20)
    {
        Guard.AgainstNull(candles, nameof(candles));
        Guard.AgainstNegativeOrZero(period, nameof(period));

        List<DonchianChannelPoint> result = [];

        for (int i = period - 1; i < candles.Count; i++)
        {
            decimal highest = decimal.MinValue;
            decimal lowest = decimal.MaxValue;

            for (int j = i - period + 1; j <= i; j++)
            {
                highest = Math.Max(highest, candles[j].High);
                lowest = Math.Min(lowest, candles[j].Low);
            }

            result.Add(new DonchianChannelPoint(candles[i].CloseTimeUtc, highest, (highest + lowest) / 2m, lowest));
        }

        return result;
    }
}
