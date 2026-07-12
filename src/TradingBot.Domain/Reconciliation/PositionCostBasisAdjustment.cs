using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Reconciliation;

/// <summary>
/// The corrected state a position should move to after merging one external fill, computed by
/// <see cref="CostBasisReconciler"/>. A preview, not a mutation — applying it for real means
/// calling the actual <c>Positions.Position.Increase</c>/<c>Reduce</c> with the same fill data,
/// which independently perform the same arithmetic this type previews and enforce the position's
/// own invariants.
/// </summary>
public sealed record PositionCostBasisAdjustment(Quantity? NewQuantity, Price AverageEntryPrice, decimal RealizedPnlDelta)
{
    /// <summary><see langword="true"/> when the external fill fully closes the position
    /// (<see cref="NewQuantity"/> is <see langword="null"/>).</summary>
    public bool ClosesPosition => NewQuantity is null;
}
