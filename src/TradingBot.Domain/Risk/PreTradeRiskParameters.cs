using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Risk;

/// <summary>
/// Configurable thresholds the twelve <see cref="PreTradeRiskCheckKind"/> checks evaluate
/// against. Distinct from <c>Configuration.SafetyCeilings</c> (hard-coded, non-negotiable upper
/// bounds) and <c>Configuration.TradingPolicy</c> (the validated operating envelope) — these are
/// risk-engine-specific tuning knobs (spread/slippage tolerance, minimum reward-to-risk, data
/// staleness windows) with sane, conservative defaults, still subject to whatever operator
/// configuration surface a later stage builds on top.
/// </summary>
public sealed record PreTradeRiskParameters
{
    private PreTradeRiskParameters(
        TimeSpan maxIntentAge,
        TimeSpan maxMarketDataAge,
        decimal maxSpreadBasisPoints,
        decimal maxSlippageBasisPoints,
        decimal minimumRewardToRiskRatio,
        decimal minimumExpectedNetEdgeBasisPoints,
        Percentage maxVolatilityConfidenceThreshold,
        Percentage balanceBufferPercent)
    {
        MaxIntentAge = maxIntentAge;
        MaxMarketDataAge = maxMarketDataAge;
        MaxSpreadBasisPoints = maxSpreadBasisPoints;
        MaxSlippageBasisPoints = maxSlippageBasisPoints;
        MinimumRewardToRiskRatio = minimumRewardToRiskRatio;
        MinimumExpectedNetEdgeBasisPoints = minimumExpectedNetEdgeBasisPoints;
        MaxVolatilityConfidenceThreshold = maxVolatilityConfidenceThreshold;
        BalanceBufferPercent = balanceBufferPercent;
    }

    /// <summary>Oldest a <c>TradeIntent</c> may be, measured from its own
    /// <c>CreatedAtUtc</c>, before <see cref="PreTradeRiskCheckKind.Freshness"/> rejects it.</summary>
    public TimeSpan MaxIntentAge { get; }

    /// <summary>Oldest the most recent supplied candle's close time may be before
    /// <see cref="PreTradeRiskCheckKind.Freshness"/> rejects the intent.</summary>
    public TimeSpan MaxMarketDataAge { get; }

    public decimal MaxSpreadBasisPoints { get; }

    public decimal MaxSlippageBasisPoints { get; }

    public decimal MinimumRewardToRiskRatio { get; }

    /// <summary>Minimum acceptable expected net edge, in basis points of the reference price,
    /// after estimated round-trip cost. Zero means the trade must merely break even or better;
    /// a positive value requires a real margin of safety.</summary>
    public decimal MinimumExpectedNetEdgeBasisPoints { get; }

    /// <summary>Regime confidence, at or above which <c>MarketRegime.Volatile</c> itself (not
    /// just <c>MarketRegime.Abnormal</c>, which always rejects) is treated as too extreme to
    /// trade.</summary>
    public Percentage MaxVolatilityConfidenceThreshold { get; }

    /// <summary>Extra headroom required above the bare notional/quantity when checking free
    /// balance, covering commission and minor price movement between proposal and fill.</summary>
    public Percentage BalanceBufferPercent { get; }

    public static PreTradeRiskParameters Create(
        TimeSpan maxIntentAge,
        TimeSpan maxMarketDataAge,
        decimal maxSpreadBasisPoints,
        decimal maxSlippageBasisPoints,
        decimal minimumRewardToRiskRatio,
        decimal minimumExpectedNetEdgeBasisPoints,
        Percentage maxVolatilityConfidenceThreshold,
        Percentage balanceBufferPercent)
    {
        if (maxIntentAge <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(maxIntentAge), maxIntentAge, "Value must be strictly positive.");
        }

        if (maxMarketDataAge <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(maxMarketDataAge), maxMarketDataAge, "Value must be strictly positive.");
        }

        Guard.AgainstNegative(maxSpreadBasisPoints, nameof(maxSpreadBasisPoints));
        Guard.AgainstNegative(maxSlippageBasisPoints, nameof(maxSlippageBasisPoints));
        Guard.AgainstNegative(minimumRewardToRiskRatio, nameof(minimumRewardToRiskRatio));

        return new PreTradeRiskParameters(
            maxIntentAge,
            maxMarketDataAge,
            maxSpreadBasisPoints,
            maxSlippageBasisPoints,
            minimumRewardToRiskRatio,
            minimumExpectedNetEdgeBasisPoints,
            maxVolatilityConfidenceThreshold,
            balanceBufferPercent);
    }

    public static PreTradeRiskParameters Default { get; } = Create(
        maxIntentAge: TimeSpan.FromMinutes(5),
        maxMarketDataAge: TimeSpan.FromMinutes(5),
        maxSpreadBasisPoints: 50m,
        maxSlippageBasisPoints: 50m,
        minimumRewardToRiskRatio: 1.2m,
        minimumExpectedNetEdgeBasisPoints: 0m,
        maxVolatilityConfidenceThreshold: Percentage.FromPercent(70m),
        balanceBufferPercent: Percentage.FromPercent(0.5m));
}
