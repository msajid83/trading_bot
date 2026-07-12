using TradingBot.Domain.Microstructure;
using TradingBot.Domain.PriceAction;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Regime;

/// <summary>
/// The small, well-defined set of already-computed metrics <see cref="MarketRegimeClassifier"/>
/// needs — deliberately decoupled from exactly which calculator in <c>Domain.Indicators</c>,
/// <c>Domain.PriceAction</c>, or <c>Domain.Microstructure</c> produced each value, the same
/// "normalized evidence, not raw calculator output" shape stage 15's
/// <c>Signals.SignalReading</c> established. A caller computes ADX, an ATR ratio, a recent
/// breakout, range containment, and data quality however it likes (typically via those existing
/// calculators) and packages the results here.
/// </summary>
public sealed record MarketRegimeEvidence
{
    private MarketRegimeEvidence(
        decimal adxValue, decimal plusDi, decimal minusDi, decimal atrRatio, bool hasRecentConfirmedBreakout,
        BreakoutDirection? confirmedBreakoutDirection, bool isPriceWithinRange, DataQualityLevel dataQuality, bool hasAbnormalBarRange)
    {
        AdxValue = adxValue;
        PlusDi = plusDi;
        MinusDi = minusDi;
        AtrRatio = atrRatio;
        HasRecentConfirmedBreakout = hasRecentConfirmedBreakout;
        ConfirmedBreakoutDirection = confirmedBreakoutDirection;
        IsPriceWithinRange = isPriceWithinRange;
        DataQuality = dataQuality;
        HasAbnormalBarRange = hasAbnormalBarRange;
    }

    /// <summary>Average Directional Index — trend strength, unsigned.</summary>
    public decimal AdxValue { get; }

    public decimal PlusDi { get; }

    public decimal MinusDi { get; }

    /// <summary>Current ATR divided by its own recent historical average — 1.0 is normal
    /// volatility, values above 1 indicate expansion.</summary>
    public decimal AtrRatio { get; }

    public bool HasRecentConfirmedBreakout { get; }

    /// <summary>Non-null only when <see cref="HasRecentConfirmedBreakout"/> is
    /// <see langword="true"/>.</summary>
    public BreakoutDirection? ConfirmedBreakoutDirection { get; }

    /// <summary>Whether price is currently contained within a known channel or support/resistance
    /// range — evidence for a ranging regime.</summary>
    public bool IsPriceWithinRange { get; }

    public DataQualityLevel DataQuality { get; }

    /// <summary>Whether the most recent bar's own range is an extreme outlier relative to average
    /// true range — a flash-crash-shaped move that should be treated as suspect rather than
    /// traded, independent of the underlying data-quality read.</summary>
    public bool HasAbnormalBarRange { get; }

    public static MarketRegimeEvidence Create(
        decimal adxValue,
        decimal plusDi,
        decimal minusDi,
        decimal atrRatio,
        bool hasRecentConfirmedBreakout,
        BreakoutDirection? confirmedBreakoutDirection,
        bool isPriceWithinRange,
        DataQualityLevel dataQuality,
        bool hasAbnormalBarRange)
    {
        Guard.AgainstNegative(adxValue, nameof(adxValue));
        Guard.AgainstNegative(plusDi, nameof(plusDi));
        Guard.AgainstNegative(minusDi, nameof(minusDi));
        Guard.AgainstNegative(atrRatio, nameof(atrRatio));

        if (hasRecentConfirmedBreakout && confirmedBreakoutDirection is null)
        {
            throw new ArgumentException(
                "confirmedBreakoutDirection must be provided when hasRecentConfirmedBreakout is true.", nameof(confirmedBreakoutDirection));
        }

        return new MarketRegimeEvidence(
            adxValue, plusDi, minusDi, atrRatio, hasRecentConfirmedBreakout, confirmedBreakoutDirection, isPriceWithinRange, dataQuality, hasAbnormalBarRange);
    }
}
