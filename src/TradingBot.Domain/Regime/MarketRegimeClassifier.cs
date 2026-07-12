using TradingBot.Domain.Microstructure;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Signals;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Regime;

/// <summary>
/// A pure, deterministic decision tree over <see cref="MarketRegimeEvidence"/>, evaluated in a
/// fixed priority order so the same evidence always produces the same verdict:
/// <list type="number">
/// <item><see cref="MarketRegime.Abnormal"/> — invalid data quality or an outlier bar range.
/// Checked first: no other regime call is trustworthy if the underlying data isn't, matching the
/// "missing, stale, conflicting or delayed data must fail closed" rule.</item>
/// <item><see cref="MarketRegime.Breakout"/> — a recently confirmed breakout. A specific,
/// time-bounded event that should be flagged even if trend/volatility metrics also qualify.</item>
/// <item><see cref="MarketRegime.Trending"/> — ADX at or above the trend threshold.</item>
/// <item><see cref="MarketRegime.Volatile"/> — the ATR ratio at or above the volatility-expansion
/// threshold.</item>
/// <item><see cref="MarketRegime.Ranging"/> — price contained within a known range (only reached
/// once trend strength has already failed to qualify above).</item>
/// <item><see cref="MarketRegime.Uncertain"/> — none of the above matched confidently.</item>
/// </list>
/// This method has no memory of any prior call — use <see cref="MarketRegimeTracker"/> when
/// hysteresis (not flipping regime on every borderline reading) is needed.
/// </summary>
public static class MarketRegimeClassifier
{
    public static MarketRegimeClassification Classify(
        MarketRegimeEvidence evidence,
        Instant observedAtUtc,
        decimal trendAdxThreshold = 25m,
        decimal volatilityAtrRatioThreshold = 1.5m,
        decimal breakoutConfidence = 0.85m,
        decimal abnormalConfidence = 0.95m,
        decimal uncertainConfidence = 0.3m)
    {
        Guard.AgainstNull(evidence, nameof(evidence));
        Guard.AgainstNegativeOrZero(trendAdxThreshold, nameof(trendAdxThreshold));
        Guard.AgainstNegativeOrZero(volatilityAtrRatioThreshold, nameof(volatilityAtrRatioThreshold));
        Guard.AgainstOutOfRange(breakoutConfidence, 0m, 1m, nameof(breakoutConfidence));
        Guard.AgainstOutOfRange(abnormalConfidence, 0m, 1m, nameof(abnormalConfidence));
        Guard.AgainstOutOfRange(uncertainConfidence, 0m, 1m, nameof(uncertainConfidence));

        if (evidence.DataQuality == DataQualityLevel.Invalid || evidence.HasAbnormalBarRange)
        {
            string reason = evidence.DataQuality == DataQualityLevel.Invalid
                ? "underlying order-book/data quality is invalid"
                : "the most recent bar's range is an extreme outlier relative to average true range";
            return new MarketRegimeClassification(
                MarketRegime.Abnormal, null, Percentage.Create(abnormalConfidence), observedAtUtc, $"Abnormal: {reason}.");
        }

        if (evidence.HasRecentConfirmedBreakout)
        {
            SignalDirection direction = evidence.ConfirmedBreakoutDirection == PriceAction.BreakoutDirection.Upward
                ? SignalDirection.Bullish
                : SignalDirection.Bearish;
            return new MarketRegimeClassification(
                MarketRegime.Breakout, direction, Percentage.Create(breakoutConfidence), observedAtUtc,
                "Breakout: a recent breakout was confirmed.");
        }

        if (evidence.AdxValue >= trendAdxThreshold)
        {
            SignalDirection direction = evidence.PlusDi > evidence.MinusDi ? SignalDirection.Bullish
                : evidence.MinusDi > evidence.PlusDi ? SignalDirection.Bearish
                : SignalDirection.Neutral;
            decimal confidence = ConfidenceBeyondThreshold(evidence.AdxValue, trendAdxThreshold, ceiling: 50m);
            return new MarketRegimeClassification(
                MarketRegime.Trending, direction, Percentage.Create(confidence), observedAtUtc,
                $"Trending: ADX {evidence.AdxValue} is at or above the trend threshold {trendAdxThreshold}.");
        }

        if (evidence.AtrRatio >= volatilityAtrRatioThreshold)
        {
            decimal confidence = ConfidenceBeyondThreshold(evidence.AtrRatio, volatilityAtrRatioThreshold, ceiling: volatilityAtrRatioThreshold * 2m);
            return new MarketRegimeClassification(
                MarketRegime.Volatile, null, Percentage.Create(confidence), observedAtUtc,
                $"Volatile: ATR ratio {evidence.AtrRatio} is at or above the volatility threshold {volatilityAtrRatioThreshold}.");
        }

        if (evidence.IsPriceWithinRange)
        {
            decimal confidence = Math.Clamp(1m - (evidence.AdxValue / trendAdxThreshold), 0m, 1m);
            return new MarketRegimeClassification(
                MarketRegime.Ranging, null, Percentage.Create(confidence), observedAtUtc,
                "Ranging: price is contained within a known range and trend strength is low.");
        }

        return new MarketRegimeClassification(
            MarketRegime.Uncertain, null, Percentage.Create(uncertainConfidence), observedAtUtc, "Uncertain: no regime rule matched confidently.");
    }

    /// <summary>How far a value has moved past a threshold, scaled to 0-1 against a ceiling where
    /// confidence saturates at 1. Degenerate configurations (a ceiling at or below the threshold)
    /// return maximal confidence rather than dividing by zero — a caller who set a ceiling that
    /// low is already at "the threshold itself is maximally confident."</summary>
    private static decimal ConfidenceBeyondThreshold(decimal value, decimal threshold, decimal ceiling)
    {
        if (ceiling <= threshold)
        {
            return 1m;
        }

        return Math.Clamp((value - threshold) / (ceiling - threshold), 0m, 1m);
    }
}
