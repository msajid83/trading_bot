using TradingBot.Domain.Orders;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Orders;

public sealed class OrderTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static Order CreateLimitOrder(decimal quantity = 1m) =>
        Order.Create(
            ClientOrderId.NewId(),
            TradeIntentId.NewId(),
            Symbol.Create("BTCUSDT"),
            TradeSide.Buy,
            OrderType.Limit,
            TimeInForce.GoodTilCanceled,
            Quantity.Create(quantity),
            Now(),
            Price.Create(50_000m));

    [Fact]
    public void Create_LimitOrderWithoutPrice_Throws()
    {
        Action act = () => Order.Create(
            ClientOrderId.NewId(),
            TradeIntentId.NewId(),
            Symbol.Create("BTCUSDT"),
            TradeSide.Buy,
            OrderType.Limit,
            TimeInForce.GoodTilCanceled,
            Quantity.Create(1m),
            Now());

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_MarketOrderWithPrice_Throws()
    {
        Action act = () => Order.Create(
            ClientOrderId.NewId(),
            TradeIntentId.NewId(),
            Symbol.Create("BTCUSDT"),
            TradeSide.Buy,
            OrderType.Market,
            TimeInForce.GoodTilCanceled,
            Quantity.Create(1m),
            Now(),
            Price.Create(50_000m));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_StartsPendingSubmission()
    {
        Order order = CreateLimitOrder();

        order.State.Should().Be(OrderState.PendingSubmission);
        order.FilledQuantity.Should().Be(0m);
        order.AverageFillPrice.Should().BeNull();
    }

    [Fact]
    public void HappyPath_SubmitAcceptFillFully_TransitionsToFilled()
    {
        Order order = CreateLimitOrder(quantity: 1m);

        order.MarkSubmitted(Now());
        order.Accept(Now(), exchangeOrderId: "EX-1");
        order.RecordFill(Fill.Create(order.Id, Price.Create(50_000m), Quantity.Create(1m), 0.5m, Asset.Create("USDT"), isMaker: true, Now()), Now());

        order.State.Should().Be(OrderState.Filled);
        order.FilledQuantity.Should().Be(1m);
        order.AverageFillPrice!.Value.Value.Should().Be(50_000m);
    }

    [Fact]
    public void PartialFills_AccumulateWeightedAveragePrice_ThenComplete()
    {
        Order order = CreateLimitOrder(quantity: 2m);
        order.MarkSubmitted(Now());
        order.Accept(Now(), "EX-1");

        order.RecordFill(Fill.Create(order.Id, Price.Create(50_000m), Quantity.Create(1m), 0.1m, Asset.Create("USDT"), true, Now()), Now());
        order.State.Should().Be(OrderState.PartiallyFilled);

        order.RecordFill(Fill.Create(order.Id, Price.Create(51_000m), Quantity.Create(1m), 0.1m, Asset.Create("USDT"), true, Now()), Now());

        order.State.Should().Be(OrderState.Filled);
        order.FilledQuantity.Should().Be(2m);
        order.AverageFillPrice!.Value.Value.Should().Be(50_500m);
        order.Fills.Should().HaveCount(2);
    }

    [Fact]
    public void RecordFill_ExceedingRequestedQuantity_ThrowsOverfillException()
    {
        Order order = CreateLimitOrder(quantity: 1m);
        order.MarkSubmitted(Now());
        order.Accept(Now(), "EX-1");

        Action act = () => order.RecordFill(
            Fill.Create(order.Id, Price.Create(50_000m), Quantity.Create(1.5m), 0m, Asset.Create("USDT"), true, Now()),
            Now());

        act.Should().Throw<OrderOverfillException>();
        order.State.Should().Be(OrderState.Accepted, "an overfill must not corrupt order state");
        order.FilledQuantity.Should().Be(0m);
    }

    [Fact]
    public void RecordFill_ForDifferentOrder_Throws()
    {
        Order order = CreateLimitOrder();
        order.MarkSubmitted(Now());
        order.Accept(Now(), "EX-1");
        Fill foreignFill = Fill.Create(OrderId.NewId(), Price.Create(50_000m), Quantity.Create(1m), 0m, Asset.Create("USDT"), true, Now());

        Action act = () => order.RecordFill(foreignFill, Now());

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void RecordFill_BeforeAccepted_Throws()
    {
        // Fail-closed: the state machine itself rejects a fill on an order the exchange has not
        // yet acknowledged, without needing a separate guard clause.
        Order order = CreateLimitOrder();
        order.MarkSubmitted(Now());

        Fill fill = Fill.Create(order.Id, Price.Create(50_000m), Quantity.Create(1m), 0m, Asset.Create("USDT"), true, Now());
        Action act = () => order.RecordFill(fill, Now());

        act.Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void CancelFlow_RequestThenConfirm_TransitionsToCancelled()
    {
        Order order = CreateLimitOrder();
        order.MarkSubmitted(Now());
        order.Accept(Now(), "EX-1");

        order.RequestCancel(Now());
        order.ConfirmCancelled(Now());

        order.State.Should().Be(OrderState.Cancelled);
    }

    [Fact]
    public void CancelRace_FillArrivesAfterCancelRequested_StillRecordsFill()
    {
        // Recovery/race scenario: a cancel was requested but a fill for previously-resting
        // quantity was already in flight at the exchange and arrives after CancelRequested.
        Order order = CreateLimitOrder(quantity: 1m);
        order.MarkSubmitted(Now());
        order.Accept(Now(), "EX-1");
        order.RequestCancel(Now());

        order.RecordFill(Fill.Create(order.Id, Price.Create(50_000m), Quantity.Create(1m), 0m, Asset.Create("USDT"), true, Now()), Now());

        order.State.Should().Be(OrderState.Filled);
    }

    [Fact]
    public void Reject_FromSubmitted_Succeeds()
    {
        Order order = CreateLimitOrder();
        order.MarkSubmitted(Now());

        order.Reject(Now(), "Insufficient balance.");

        order.State.Should().Be(OrderState.Rejected);
    }

    [Fact]
    public void MarkSubmissionFailed_FromPendingSubmission_Succeeds()
    {
        Order order = CreateLimitOrder();

        order.MarkSubmissionFailed(Now(), "Network timeout before exchange ack.");

        order.State.Should().Be(OrderState.Failed);
    }

    [Fact]
    public void ConcurrentFills_NeverExceedRequestedQuantity()
    {
        // "No unsafe balance race" invariant: fire many 0.01-unit fills concurrently against a
        // 1-unit order (100 fills = exact fill) and confirm the final filled quantity is never
        // corrupted or over-applied despite the race.
        Order order = CreateLimitOrder(quantity: 1m);
        order.MarkSubmitted(Now());
        order.Accept(Now(), "EX-1");

        Parallel.For(0, 100, _ =>
        {
            Fill fill = Fill.Create(order.Id, Price.Create(50_000m), Quantity.Create(0.01m), 0m, Asset.Create("USDT"), true, Now());
            order.RecordFill(fill, Now());
        });

        order.FilledQuantity.Should().Be(1m);
        order.State.Should().Be(OrderState.Filled);
        order.Fills.Should().HaveCount(100);
    }
}
