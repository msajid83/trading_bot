using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Futures;

/// <summary>
/// Configurable thresholds <see cref="FuturesPreTradeRiskEngine"/>'s checks evaluate against —
/// the futures analog of <c>Risk.PreTradeRiskParameters</c>. <see cref="MaintenanceMarginRate"/> is
/// a deliberate simplification: real exchanges apply a tiered maintenance-margin-rate schedule
/// keyed on notional bracket, which this codebase does not model; a single conservative flat rate
/// is used instead for both the liquidation-distance estimate and the maintenance-margin check,
/// documented here rather than silently assumed.
/// </summary>
public sealed record FuturesRiskParameters
{
    private FuturesRiskParameters(
        int maxLeverage,
        Percentage minLiquidationDistancePercent,
        Percentage maxMaintenanceMarginRatio,
        Percentage maintenanceMarginRate,
        decimal minFundingAdjustedEdgeBasisPoints)
    {
        MaxLeverage = maxLeverage;
        MinLiquidationDistancePercent = minLiquidationDistancePercent;
        MaxMaintenanceMarginRatio = maxMaintenanceMarginRatio;
        MaintenanceMarginRate = maintenanceMarginRate;
        MinFundingAdjustedEdgeBasisPoints = minFundingAdjustedEdgeBasisPoints;
    }

    public int MaxLeverage { get; }

    /// <summary>Smallest acceptable distance between the reference price and the estimated
    /// liquidation price, as a fraction of the reference price.</summary>
    public Percentage MinLiquidationDistancePercent { get; }

    /// <summary>Largest acceptable account maintenance-margin ratio (<c>TotalMaintMargin /
    /// TotalMarginBalance</c>) before new (non-reduce-only) exposure is rejected.</summary>
    public Percentage MaxMaintenanceMarginRatio { get; }

    /// <summary>The flat maintenance-margin-rate simplification described in this type's own doc
    /// comment — used by <see cref="FuturesLiquidationCalculator"/>.</summary>
    public Percentage MaintenanceMarginRate { get; }

    /// <summary>Minimum acceptable net edge, in basis points of the reference price, after
    /// estimated funding cost over the position's expected holding period. Zero means the trade
    /// must merely break even or better after funding.</summary>
    public decimal MinFundingAdjustedEdgeBasisPoints { get; }

    public static FuturesRiskParameters Create(
        int maxLeverage,
        Percentage minLiquidationDistancePercent,
        Percentage maxMaintenanceMarginRatio,
        Percentage maintenanceMarginRate,
        decimal minFundingAdjustedEdgeBasisPoints)
    {
        Guard.AgainstNegativeOrZero(maxLeverage, nameof(maxLeverage));

        return new FuturesRiskParameters(
            maxLeverage, minLiquidationDistancePercent, maxMaintenanceMarginRatio, maintenanceMarginRate, minFundingAdjustedEdgeBasisPoints);
    }

    public static FuturesRiskParameters Default { get; } = Create(
        maxLeverage: 10,
        minLiquidationDistancePercent: Percentage.FromPercent(15m),
        maxMaintenanceMarginRatio: Percentage.FromPercent(50m),
        maintenanceMarginRate: Percentage.FromPercent(0.5m),
        minFundingAdjustedEdgeBasisPoints: 0m);
}
