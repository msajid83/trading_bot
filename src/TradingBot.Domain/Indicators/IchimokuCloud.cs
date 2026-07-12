using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>
/// Ichimoku Kinko Hyo's five component lines. See <see cref="IchimokuPoint"/> for why the
/// conventional forward/backward displacement is not applied here. Output starts once the largest
/// configured window (<c>leadingSpanBPeriod</c>, conventionally 52) is available, so every field
/// of every emitted point is simultaneously ready — no partially-populated rows.
/// </summary>
public static class IchimokuCloud
{
    public static IReadOnlyList<IchimokuPoint> Calculate(
        IReadOnlyList<Candle> candles, int conversionPeriod = 9, int basePeriod = 26, int leadingSpanBPeriod = 52)
    {
        Guard.AgainstNull(candles, nameof(candles));
        Guard.AgainstNegativeOrZero(conversionPeriod, nameof(conversionPeriod));
        Guard.AgainstNegativeOrZero(basePeriod, nameof(basePeriod));
        Guard.AgainstNegativeOrZero(leadingSpanBPeriod, nameof(leadingSpanBPeriod));

        List<IchimokuPoint> result = [];

        for (int i = leadingSpanBPeriod - 1; i < candles.Count; i++)
        {
            decimal tenkanSen = Midpoint(candles, i, conversionPeriod);
            decimal kijunSen = Midpoint(candles, i, basePeriod);
            decimal senkouSpanA = (tenkanSen + kijunSen) / 2m;
            decimal senkouSpanB = Midpoint(candles, i, leadingSpanBPeriod);
            decimal chikouSpan = candles[i].Close;

            result.Add(new IchimokuPoint(candles[i].CloseTimeUtc, tenkanSen, kijunSen, senkouSpanA, senkouSpanB, chikouSpan));
        }

        return result;
    }

    private static decimal Midpoint(IReadOnlyList<Candle> candles, int endIndex, int period)
    {
        decimal highest = decimal.MinValue;
        decimal lowest = decimal.MaxValue;

        for (int j = endIndex - period + 1; j <= endIndex; j++)
        {
            highest = Math.Max(highest, candles[j].High);
            lowest = Math.Min(lowest, candles[j].Low);
        }

        return (highest + lowest) / 2m;
    }
}
