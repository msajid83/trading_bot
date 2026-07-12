namespace TradingBot.Domain.Reconciliation;

/// <summary>The corrective action a <see cref="ReconciliationMismatch"/> recommends. Every action
/// except <see cref="RequireManualReview"/> updates *local* state to match the exchange — per
/// "exchange authority", the exchange's reported state is never second-guessed or overwritten by
/// local assumptions.</summary>
public enum ReconciliationAction
{
    None,

    /// <summary>Advance the local <c>Orders.Order</c> to match the exchange-reported status/fill
    /// quantity.</summary>
    UpdateLocalOrderStatus,

    /// <summary>Create a local record for an exchange order/fill this platform never initiated.</summary>
    RecordExternalTrade,

    /// <summary>Apply a <see cref="PositionCostBasisAdjustment"/> to the affected
    /// <c>Positions.Position</c>.</summary>
    AdjustPositionCostBasis,

    /// <summary>An operator must review this mismatch before trading resumes — used when the
    /// discrepancy cannot be safely auto-resolved (e.g. local state with no exchange record at
    /// all, or an external fill large enough to flip a position's direction).</summary>
    RequireManualReview,
}
