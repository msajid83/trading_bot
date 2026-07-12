using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Reconciliation;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Reconciliation;

/// <summary>
/// Coverage for <see cref="CostBasisReconciler"/>, including a cross-check that its math matches
/// <see cref="Position.Increase"/>/<see cref="Position.Reduce"/> exactly — the whole point of this
/// type is previewing what those methods would produce, not an independent formula.
/// </summary>
public sealed class CostBasisReconcilerTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public void ApplyExternalFill_LongPositionBuyAdds_ComputesWeightedAverage()
    {
        PositionCostBasisAdjustment adjustment = CostBasisReconciler.ApplyExternalFill(
            PositionSide.Long, Quantity.Create(1m), Price.Create(100m), TradeSide.Buy, Quantity.Create(1m), Price.Create(110m));

        adjustment.NewQuantity!.Value.Value.Should().Be(2m);
        adjustment.AverageEntryPrice.Value.Should().Be(105m);
        adjustment.RealizedPnlDelta.Should().Be(0m);
        adjustment.ClosesPosition.Should().BeFalse();
    }

    [Fact]
    public void ApplyExternalFill_LongPositionSellReduces_ComputesRealizedPnl()
    {
        PositionCostBasisAdjustment adjustment = CostBasisReconciler.ApplyExternalFill(
            PositionSide.Long, Quantity.Create(2m), Price.Create(100m), TradeSide.Sell, Quantity.Create(1m), Price.Create(110m));

        adjustment.NewQuantity!.Value.Value.Should().Be(1m);
        adjustment.AverageEntryPrice.Value.Should().Be(100m, "reducing does not change the average entry price of what remains");
        adjustment.RealizedPnlDelta.Should().Be(10m);
    }

    [Fact]
    public void ApplyExternalFill_LongPositionSellClosesExactly_NewQuantityIsNull()
    {
        PositionCostBasisAdjustment adjustment = CostBasisReconciler.ApplyExternalFill(
            PositionSide.Long, Quantity.Create(1m), Price.Create(100m), TradeSide.Sell, Quantity.Create(1m), Price.Create(90m));

        adjustment.NewQuantity.Should().BeNull();
        adjustment.ClosesPosition.Should().BeTrue();
        adjustment.RealizedPnlDelta.Should().Be(-10m);
    }

    [Fact]
    public void ApplyExternalFill_ShortPositionBuyReduces_ComputesRealizedPnl()
    {
        PositionCostBasisAdjustment adjustment = CostBasisReconciler.ApplyExternalFill(
            PositionSide.Short, Quantity.Create(2m), Price.Create(100m), TradeSide.Buy, Quantity.Create(1m), Price.Create(90m));

        adjustment.NewQuantity!.Value.Value.Should().Be(1m);
        adjustment.RealizedPnlDelta.Should().Be(10m, "buying back a short below entry price is a gain");
    }

    [Fact]
    public void ApplyExternalFill_ShortPositionSellAdds_ComputesWeightedAverage()
    {
        PositionCostBasisAdjustment adjustment = CostBasisReconciler.ApplyExternalFill(
            PositionSide.Short, Quantity.Create(1m), Price.Create(100m), TradeSide.Sell, Quantity.Create(1m), Price.Create(90m));

        adjustment.NewQuantity!.Value.Value.Should().Be(2m);
        adjustment.AverageEntryPrice.Value.Should().Be(95m);
    }

    [Fact]
    public void ApplyExternalFill_FillExceedsCurrentQuantity_Throws()
    {
        Action act = () => CostBasisReconciler.ApplyExternalFill(
            PositionSide.Long, Quantity.Create(1m), Price.Create(100m), TradeSide.Sell, Quantity.Create(5m), Price.Create(90m));

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ApplyExternalFill_MatchesPositionIncreaseMathExactly()
    {
        Position position = Position.Open(BtcUsdt, PositionSide.Long, Quantity.Create(1m), Price.Create(100m), At);

        PositionCostBasisAdjustment preview = CostBasisReconciler.ApplyExternalFill(
            PositionSide.Long, position.Quantity, position.AverageEntryPrice, TradeSide.Buy, Quantity.Create(3m), Price.Create(120m));

        position.Increase(Quantity.Create(3m), Price.Create(120m), At);

        preview.NewQuantity!.Value.Value.Should().Be(position.Quantity.Value);
        preview.AverageEntryPrice.Value.Should().Be(position.AverageEntryPrice.Value);
    }

    [Fact]
    public void ApplyExternalFill_MatchesPositionReduceMathExactly()
    {
        Position position = Position.Open(BtcUsdt, PositionSide.Long, Quantity.Create(3m), Price.Create(100m), At);

        PositionCostBasisAdjustment preview = CostBasisReconciler.ApplyExternalFill(
            PositionSide.Long, position.Quantity, position.AverageEntryPrice, TradeSide.Sell, Quantity.Create(1m), Price.Create(115m));

        position.Reduce(Quantity.Create(1m), Price.Create(115m), At);

        preview.NewQuantity!.Value.Value.Should().Be(position.Quantity.Value);
        preview.RealizedPnlDelta.Should().Be(position.RealizedPnl);
    }
}
