using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>
/// MACD (Moving Average Convergence/Divergence): the difference between a fast and a slow EMA of
/// closing price (the MACD line), an EMA of that line itself (the signal line), and their
/// difference (the histogram). The signal line's own EMA starts <c>signalPeriod</c> bars after the
/// MACD line does, so the two are joined by timestamp — only bars where both lines are already
/// available produce an output point.
/// </summary>
public static class MovingAverageConvergenceDivergence
{
    public static IReadOnlyList<MacdPoint> Calculate(
        IReadOnlyList<Candle> candles, int fastPeriod = 12, int slowPeriod = 26, int signalPeriod = 9)
    {
        Guard.AgainstNull(candles, nameof(candles));
        Guard.AgainstNegativeOrZero(fastPeriod, nameof(fastPeriod));
        Guard.AgainstNegativeOrZero(slowPeriod, nameof(slowPeriod));
        Guard.AgainstNegativeOrZero(signalPeriod, nameof(signalPeriod));

        List<IndicatorPoint> closes = PriceSeries.Close(candles);
        IReadOnlyList<IndicatorPoint> fastEma = ExponentialMovingAverage.CalculateFromValues(closes, fastPeriod);
        IReadOnlyList<IndicatorPoint> slowEma = ExponentialMovingAverage.CalculateFromValues(closes, slowPeriod);

        Dictionary<Instant, decimal> fastByTimestamp = fastEma.ToDictionary(p => p.Timestamp, p => p.Value);
        List<IndicatorPoint> macdLine = [];
        foreach (IndicatorPoint slowPoint in slowEma)
        {
            if (fastByTimestamp.TryGetValue(slowPoint.Timestamp, out decimal fastValue))
            {
                macdLine.Add(new IndicatorPoint(slowPoint.Timestamp, fastValue - slowPoint.Value));
            }
        }

        IReadOnlyList<IndicatorPoint> signalLine = ExponentialMovingAverage.CalculateFromValues(macdLine, signalPeriod);

        Dictionary<Instant, decimal> macdByTimestamp = macdLine.ToDictionary(p => p.Timestamp, p => p.Value);
        List<MacdPoint> result = new(signalLine.Count);
        foreach (IndicatorPoint signalPoint in signalLine)
        {
            decimal macdValue = macdByTimestamp[signalPoint.Timestamp];
            result.Add(new MacdPoint(signalPoint.Timestamp, macdValue, signalPoint.Value, macdValue - signalPoint.Value));
        }

        return result;
    }
}
