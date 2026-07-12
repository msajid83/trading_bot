using TradingBot.Domain.Positions;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Reconciliation;

/// <summary>
/// Computes what a position's cost basis *should become* after merging one external fill —
/// the "cost basis" concern stage 27's objective names, made necessary specifically because an
/// external/manual fill was never priced through this platform's own order flow. Deliberately a
/// preview, not a mutation: the arithmetic here intentionally mirrors
/// <c>Positions.Position.Increase</c>'s quantity-weighted average and
/// <c>Position.Reduce</c>'s realized-PnL calculation exactly, so a caller applying the real
/// correction via those same methods is guaranteed to land on the number this type already
/// previewed — one formula, computed once, not two independently-maintained copies of it.
/// </summary>
public static class CostBasisReconciler
{
    /// <summary>
    /// <paramref name="fillQuantity"/> greater than <paramref name="currentQuantity"/> on a
    /// reducing fill would flip the position's direction (e.g. a sell larger than an entire long)
    /// — <c>Position.Reduce</c> has no such operation, and neither does this method: it throws
    /// rather than silently capping or guessing the resulting short/long size, leaving that case
    /// for <see cref="ReconciliationEngine"/> to flag as requiring manual review instead.
    /// </summary>
    public static PositionCostBasisAdjustment ApplyExternalFill(
        PositionSide positionSide, Quantity currentQuantity, Price currentAverageEntryPrice, TradeSide fillSide, Quantity fillQuantity, Price fillPrice)
    {
        bool isAdding = (positionSide == PositionSide.Long && fillSide == TradeSide.Buy)
            || (positionSide == PositionSide.Short && fillSide == TradeSide.Sell);

        if (isAdding)
        {
            decimal previousNotional = currentAverageEntryPrice.Value * currentQuantity.Value;
            decimal additionalNotional = fillPrice.Value * fillQuantity.Value;
            decimal newQuantity = currentQuantity.Value + fillQuantity.Value;

            return new PositionCostBasisAdjustment(
                Quantity.Create(newQuantity), Price.Create((previousNotional + additionalNotional) / newQuantity), RealizedPnlDelta: 0m);
        }

        if (fillQuantity.Value > currentQuantity.Value)
        {
            throw new InvalidOperationException(
                $"External fill quantity {fillQuantity} exceeds the position's current quantity {currentQuantity}; " +
                "this would flip the position's direction, which reconciliation does not do automatically.");
        }

        decimal priceDelta = positionSide == PositionSide.Long
            ? fillPrice.Value - currentAverageEntryPrice.Value
            : currentAverageEntryPrice.Value - fillPrice.Value;
        decimal realizedPnlDelta = priceDelta * fillQuantity.Value;
        decimal remaining = currentQuantity.Value - fillQuantity.Value;

        return remaining > 0m
            ? new PositionCostBasisAdjustment(Quantity.Create(remaining), currentAverageEntryPrice, realizedPnlDelta)
            : new PositionCostBasisAdjustment(null, currentAverageEntryPrice, realizedPnlDelta);
    }
}
