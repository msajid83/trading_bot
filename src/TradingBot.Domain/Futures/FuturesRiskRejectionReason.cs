namespace TradingBot.Domain.Futures;

/// <summary>Categorized reasons <see cref="FuturesPreTradeRiskEngine"/> rejected a
/// <see cref="FuturesOrderRequest"/> — the futures analog of <c>Risk.RiskRejectionReason</c>, kept
/// as a distinct enum rather than extending that one since none of these categories have a spot
/// equivalent (leverage, liquidation distance, maintenance margin, and funding cost are all
/// futures-only concepts).</summary>
public enum FuturesRiskRejectionReason
{
    /// <summary><c>Configuration.SafetyCeilings.FuturesTradingPermitted</c> is <see langword="false"/>.</summary>
    FuturesTradingNotPermitted,

    /// <summary>The account's position mode is not <see cref="PositionMode.OneWay"/>.</summary>
    PositionModeNotOneWay,

    /// <summary>The request's <see cref="MarginType"/> is not <see cref="MarginType.Isolated"/>.</summary>
    MarginTypeNotIsolated,

    /// <summary>The safety state is degraded, or the account's maintenance margin ratio is
    /// elevated, and the request is not <see cref="FuturesOrderRequest.ReduceOnly"/>.</summary>
    ReduceOnlyRequired,

    /// <summary>Requested leverage exceeds <c>FuturesRiskParameters.MaxLeverage</c>.</summary>
    ExceedsLeverageLimit,

    /// <summary>Estimated liquidation distance is below <c>FuturesRiskParameters.
    /// MinLiquidationDistancePercent</c>.</summary>
    LiquidationDistanceTooClose,

    /// <summary>Account maintenance margin ratio is at or above <c>FuturesRiskParameters.
    /// MaxMaintenanceMarginRatio</c>.</summary>
    MaintenanceMarginBreach,

    /// <summary>Expected edge, net of estimated funding cost over the expected holding period, is
    /// not positive enough.</summary>
    NegativeFundingAdjustedEdge,

    /// <summary>A check's required input (account snapshot, mark price) was not supplied. Per the
    /// master prompt's "missing, stale, conflicting or delayed data must fail closed" rule, this
    /// is a rejection, not a skipped check.</summary>
    DataUnavailable,
}
