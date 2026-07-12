using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>
/// Wilder's Average Directional Index: measures trend strength independent of direction. Built
/// from Wilder-smoothed +DM/-DM/true-range series (yielding +DI/-DI and the per-bar directional
/// index DX), which is itself Wilder-smoothed a second time to produce ADX — the standard
/// two-pass construction, which is why ADX needs roughly twice <c>period</c> bars of warm-up
/// before its first value, unlike the single-pass indicators in this library.
/// </summary>
public static class AverageDirectionalIndex
{
    public static IReadOnlyList<AverageDirectionalIndexPoint> Calculate(IReadOnlyList<Candle> candles, int period = 14)
    {
        Guard.AgainstNull(candles, nameof(candles));
        Guard.AgainstNegativeOrZero(period, nameof(period));

        if (candles.Count < 2)
        {
            return [];
        }

        List<IndicatorPoint> plusDm = new(candles.Count - 1);
        List<IndicatorPoint> minusDm = new(candles.Count - 1);
        List<IndicatorPoint> trueRange = new(candles.Count - 1);

        for (int i = 1; i < candles.Count; i++)
        {
            Candle current = candles[i];
            Candle previous = candles[i - 1];

            decimal upMove = current.High - previous.High;
            decimal downMove = previous.Low - current.Low;

            decimal plus = upMove > downMove && upMove > 0m ? upMove : 0m;
            decimal minus = downMove > upMove && downMove > 0m ? downMove : 0m;

            plusDm.Add(new IndicatorPoint(current.CloseTimeUtc, plus));
            minusDm.Add(new IndicatorPoint(current.CloseTimeUtc, minus));
            trueRange.Add(new IndicatorPoint(
                current.CloseTimeUtc,
                Math.Max(current.High - current.Low, Math.Max(Math.Abs(current.High - previous.Close), Math.Abs(current.Low - previous.Close)))));
        }

        IReadOnlyList<IndicatorPoint> smoothedPlusDm = WilderSmoothing.Calculate(plusDm, period);
        IReadOnlyList<IndicatorPoint> smoothedMinusDm = WilderSmoothing.Calculate(minusDm, period);
        IReadOnlyList<IndicatorPoint> smoothedTrueRange = WilderSmoothing.Calculate(trueRange, period);

        // All three inputs share identical length and timestamps, so all three smoothed outputs
        // do too — no join needed here, only for the second smoothing pass below.
        List<IndicatorPoint> plusDi = new(smoothedTrueRange.Count);
        List<IndicatorPoint> minusDi = new(smoothedTrueRange.Count);
        List<IndicatorPoint> directionalIndex = new(smoothedTrueRange.Count);

        for (int i = 0; i < smoothedTrueRange.Count; i++)
        {
            decimal tr = smoothedTrueRange[i].Value;
            decimal plus = tr == 0m ? 0m : 100m * smoothedPlusDm[i].Value / tr;
            decimal minus = tr == 0m ? 0m : 100m * smoothedMinusDm[i].Value / tr;
            decimal sum = plus + minus;
            decimal dx = sum == 0m ? 0m : 100m * Math.Abs(plus - minus) / sum;

            plusDi.Add(new IndicatorPoint(smoothedTrueRange[i].Timestamp, plus));
            minusDi.Add(new IndicatorPoint(smoothedTrueRange[i].Timestamp, minus));
            directionalIndex.Add(new IndicatorPoint(smoothedTrueRange[i].Timestamp, dx));
        }

        IReadOnlyList<IndicatorPoint> adx = WilderSmoothing.Calculate(directionalIndex, period);

        Dictionary<Instant, decimal> plusDiByTimestamp = plusDi.ToDictionary(p => p.Timestamp, p => p.Value);
        Dictionary<Instant, decimal> minusDiByTimestamp = minusDi.ToDictionary(p => p.Timestamp, p => p.Value);

        List<AverageDirectionalIndexPoint> result = new(adx.Count);
        foreach (IndicatorPoint adxPoint in adx)
        {
            result.Add(new AverageDirectionalIndexPoint(
                adxPoint.Timestamp, adxPoint.Value, plusDiByTimestamp[adxPoint.Timestamp], minusDiByTimestamp[adxPoint.Timestamp]));
        }

        return result;
    }
}
