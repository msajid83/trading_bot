using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.PriceAction;

/// <summary>
/// Scans consecutive swing points for the canonical reversal chart shapes: a double top/bottom
/// (three alternating swings, the two outer ones roughly equal) and a head-and-shoulders / inverse
/// (five alternating swings, the middle one more extreme than the two roughly-equal outer ones).
/// A shape match alone is only a candidate; <see cref="ChartPatternMatch.ConfirmedAtUtc"/> is set
/// only once a later candle actually closes through the neckline, exactly mirroring how a chartist
/// would treat an unconfirmed pattern as tentative until price proves it.
/// </summary>
public static class ChartPatternDetector
{
    public static IReadOnlyList<ChartPatternMatch> Detect(IReadOnlyList<Candle> candles, int swingLookback = 2, decimal priceTolerancePercent = 2m)
    {
        Guard.AgainstNull(candles, nameof(candles));
        Guard.AgainstNegativeOrZero(swingLookback, nameof(swingLookback));
        Guard.AgainstNegativeOrZero(priceTolerancePercent, nameof(priceTolerancePercent));

        IReadOnlyList<SwingPoint> swings = SwingPointDetector.Detect(candles, swingLookback);
        List<ChartPatternMatch> result = [];

        for (int i = 0; i + 2 < swings.Count; i++)
        {
            if (swings[i].Type == SwingPointType.High && swings[i + 1].Type == SwingPointType.Low && swings[i + 2].Type == SwingPointType.High
                && WithinTolerance(swings[i].Price, swings[i + 2].Price, priceTolerancePercent))
            {
                result.Add(BuildMatch(
                    ChartPatternKind.DoubleTop, swings[i + 1].Price, [swings[i], swings[i + 1], swings[i + 2]], candles, isBearishConfirmation: true));
            }

            if (swings[i].Type == SwingPointType.Low && swings[i + 1].Type == SwingPointType.High && swings[i + 2].Type == SwingPointType.Low
                && WithinTolerance(swings[i].Price, swings[i + 2].Price, priceTolerancePercent))
            {
                result.Add(BuildMatch(
                    ChartPatternKind.DoubleBottom, swings[i + 1].Price, [swings[i], swings[i + 1], swings[i + 2]], candles, isBearishConfirmation: false));
            }
        }

        for (int i = 0; i + 4 < swings.Count; i++)
        {
            if (swings[i].Type == SwingPointType.High && swings[i + 1].Type == SwingPointType.Low && swings[i + 2].Type == SwingPointType.High
                && swings[i + 3].Type == SwingPointType.Low && swings[i + 4].Type == SwingPointType.High
                && swings[i + 2].Price > swings[i].Price && swings[i + 2].Price > swings[i + 4].Price
                && WithinTolerance(swings[i].Price, swings[i + 4].Price, priceTolerancePercent))
            {
                decimal neckline = (swings[i + 1].Price + swings[i + 3].Price) / 2m;
                result.Add(BuildMatch(
                    ChartPatternKind.HeadAndShoulders, neckline,
                    [swings[i], swings[i + 1], swings[i + 2], swings[i + 3], swings[i + 4]], candles, isBearishConfirmation: true));
            }

            if (swings[i].Type == SwingPointType.Low && swings[i + 1].Type == SwingPointType.High && swings[i + 2].Type == SwingPointType.Low
                && swings[i + 3].Type == SwingPointType.High && swings[i + 4].Type == SwingPointType.Low
                && swings[i + 2].Price < swings[i].Price && swings[i + 2].Price < swings[i + 4].Price
                && WithinTolerance(swings[i].Price, swings[i + 4].Price, priceTolerancePercent))
            {
                decimal neckline = (swings[i + 1].Price + swings[i + 3].Price) / 2m;
                result.Add(BuildMatch(
                    ChartPatternKind.InverseHeadAndShoulders, neckline,
                    [swings[i], swings[i + 1], swings[i + 2], swings[i + 3], swings[i + 4]], candles, isBearishConfirmation: false));
            }
        }

        return result;
    }

    private static ChartPatternMatch BuildMatch(
        ChartPatternKind kind, decimal neckline, IReadOnlyList<SwingPoint> constituents, IReadOnlyList<Candle> candles, bool isBearishConfirmation)
    {
        Instant lastSwingTimestamp = constituents[^1].Timestamp;
        Instant? confirmedAt = null;

        foreach (Candle candle in candles)
        {
            if (candle.CloseTimeUtc.Value <= lastSwingTimestamp.Value)
            {
                continue;
            }

            if (isBearishConfirmation && candle.Close < neckline)
            {
                confirmedAt = candle.CloseTimeUtc;
                break;
            }

            if (!isBearishConfirmation && candle.Close > neckline)
            {
                confirmedAt = candle.CloseTimeUtc;
                break;
            }
        }

        return new ChartPatternMatch(kind, neckline, constituents, confirmedAt);
    }

    private static bool WithinTolerance(decimal a, decimal b, decimal tolerancePercent) =>
        Math.Abs(a - b) / Math.Max(a, b) <= tolerancePercent / 100m;
}
