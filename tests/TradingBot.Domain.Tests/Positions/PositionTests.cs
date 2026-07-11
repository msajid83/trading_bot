using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Positions;

public sealed class PositionTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static Position OpenLongPosition(decimal quantity = 1m, decimal entryPrice = 50_000m) =>
        Position.Open(Symbol.Create("BTCUSDT"), PositionSide.Long, Quantity.Create(quantity), Price.Create(entryPrice), Now());

    [Fact]
    public void Open_StartsInOpenState()
    {
        Position position = OpenLongPosition();

        position.State.Should().Be(PositionState.Open);
        position.RealizedPnl.Should().Be(0m);
    }

    [Fact]
    public void Increase_UpdatesWeightedAverageEntryPrice()
    {
        Position position = OpenLongPosition(quantity: 1m, entryPrice: 50_000m);

        position.Increase(Quantity.Create(1m), Price.Create(52_000m), Now());

        position.Quantity.Value.Should().Be(2m);
        position.AverageEntryPrice.Value.Should().Be(51_000m);
        position.State.Should().Be(PositionState.Open);
    }

    [Fact]
    public void Reduce_PartialExit_RealizesProportionalPnlAndStaysOpen()
    {
        Position position = OpenLongPosition(quantity: 2m, entryPrice: 50_000m);

        position.Reduce(Quantity.Create(1m), Price.Create(51_000m), Now());

        position.State.Should().Be(PositionState.Open);
        position.Quantity.Value.Should().Be(1m);
        position.RealizedPnl.Should().Be(1_000m);
    }

    [Fact]
    public void Reduce_FullExit_ClosesPosition()
    {
        Position position = OpenLongPosition(quantity: 1m, entryPrice: 50_000m);

        position.Reduce(Quantity.Create(1m), Price.Create(55_000m), Now());

        position.State.Should().Be(PositionState.Closed);
        position.RealizedPnl.Should().Be(5_000m);
        position.ClosedAtUtc.Should().NotBeNull();
    }

    [Fact]
    public void Reduce_ShortPosition_RealizesInverseDelta()
    {
        Position position = Position.Open(
            Symbol.Create("BTCUSDT"), PositionSide.Short, Quantity.Create(1m), Price.Create(50_000m), Now());

        position.Reduce(Quantity.Create(1m), Price.Create(48_000m), Now());

        position.RealizedPnl.Should().Be(2_000m);
    }

    [Fact]
    public void Reduce_MoreThanOpenQuantity_Throws()
    {
        Position position = OpenLongPosition(quantity: 1m);

        Action act = () => position.Reduce(Quantity.Create(2m), Price.Create(50_000m), Now());

        act.Should().Throw<InvalidOperationException>();
        position.State.Should().Be(PositionState.Open);
    }

    [Fact]
    public void Liquidate_FromOpen_TransitionsToLiquidatedAndRealizesPnl()
    {
        Position position = OpenLongPosition(quantity: 1m, entryPrice: 50_000m);

        position.Liquidate(Price.Create(40_000m), Now(), "Margin call.");

        position.State.Should().Be(PositionState.Liquidated);
        position.RealizedPnl.Should().Be(-10_000m);
        position.ClosedAtUtc.Should().NotBeNull();
    }

    [Fact]
    public void Liquidate_AfterAlreadyClosed_Throws()
    {
        Position position = OpenLongPosition(quantity: 1m);
        position.Reduce(Quantity.Create(1m), Price.Create(50_000m), Now());

        Action act = () => position.Liquidate(Price.Create(40_000m), Now(), "too late");

        act.Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void ConcurrentIncreases_NeverLoseAnUpdate()
    {
        // "No unsafe balance race": 50 threads each add 0.01 units concurrently; the final
        // quantity must reflect every single increase, not a lost update from a race.
        Position position = OpenLongPosition(quantity: 1m, entryPrice: 50_000m);

        Parallel.For(0, 50, _ => position.Increase(Quantity.Create(0.01m), Price.Create(50_000m), Now()));

        position.Quantity.Value.Should().Be(1.5m);
    }
}
