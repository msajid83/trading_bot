namespace TradingBot.Domain.TradeIntents;

/// <summary>
/// Lifecycle of a <see cref="TradeIntent"/>. A strategy creates one in <see cref="Proposed"/>;
/// it must pass through <see cref="PendingRiskEvaluation"/> and receive an explicit
/// <see cref="Approved"/> verdict from the risk engine before anything downstream may act on
/// it — the risk engine is the final authority for every order, so there is no path from
/// <see cref="Proposed"/> directly to <see cref="Approved"/>.
/// </summary>
public enum TradeIntentState
{
    Proposed,
    PendingRiskEvaluation,
    Approved,
    Rejected,
    Expired,

    /// <summary>Approved but never acted on (e.g. the execution window closed) and explicitly
    /// discarded rather than silently forgotten.</summary>
    Discarded,
}
