using TradingBot.Domain.Microstructure;
using TradingBot.Domain.PriceAction;
using TradingBot.Domain.Regime;

namespace TradingBot.Domain.Tests.Regime;

/// <summary>Builds <see cref="MarketRegimeEvidence"/> with a "nothing matches, falls through to
/// Uncertain" baseline (low ADX, ATR ratio 1, no breakout, not range-contained, high data
/// quality) — each test overrides only the fields relevant to the rule under test.</summary>
internal static class RegimeEvidenceFixture
{
    public static MarketRegimeEvidence Evidence(
        decimal adxValue = 10m,
        decimal plusDi = 10m,
        decimal minusDi = 10m,
        decimal atrRatio = 1m,
        bool hasRecentConfirmedBreakout = false,
        BreakoutDirection? confirmedBreakoutDirection = null,
        bool isPriceWithinRange = false,
        DataQualityLevel dataQuality = DataQualityLevel.High,
        bool hasAbnormalBarRange = false) =>
        MarketRegimeEvidence.Create(
            adxValue, plusDi, minusDi, atrRatio, hasRecentConfirmedBreakout, confirmedBreakoutDirection,
            isPriceWithinRange, dataQuality, hasAbnormalBarRange);
}
