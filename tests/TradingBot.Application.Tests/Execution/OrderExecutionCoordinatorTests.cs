using TradingBot.Application.Exchange;
using TradingBot.Application.Execution;
using TradingBot.Domain.Account;
using TradingBot.Domain.Orders;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.Execution;

/// <summary>
/// Coverage for <see cref="OrderExecutionCoordinator"/>: submission (market/limit, deterministic
/// client id, immediate fills), rejection, unknown-state resolution (the ambiguous-outcome
/// recovery path), cancellation, and reactive fill reconciliation via
/// <see cref="OrderExecutionCoordinator.ApplyOrderUpdate"/>.
/// </summary>
public sealed class OrderExecutionCoordinatorTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Asset Usdt = Asset.Create("USDT");
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static TradeIntent ApprovedIntent()
    {
        TradeIntent intent = TradeIntent.Create(
            "TestStrategy", BtcUsdt, TradeSide.Buy, Quantity.Create(0.01m), "Test rationale.", At, Price.Create(50_000m));
        intent.SubmitForRiskEvaluation(At);
        intent.Approve(At, "Approved for test.");
        return intent;
    }

    private static ExchangeOrderAck Ack(
        ClientOrderId clientOrderId, ExchangeOrderStatus status, decimal executedQuantity, IReadOnlyList<ExchangeOrderFill>? fills = null) =>
        new("999", clientOrderId, status, executedQuantity, fills ?? [], At);

    // ---- Normal path ----

    [Fact]
    public async Task SubmitAsync_MarketOrderImmediateFill_AcceptsAndRecordsFills()
    {
        TradeIntent intent = ApprovedIntent();
        var gateway = new FakeOrderGatewayClient
        {
            PlaceOrderHandler = req => Task.FromResult(Ack(
                req.ClientOrderId, ExchangeOrderStatus.Filled, 0.01m,
                [new ExchangeOrderFill(Price.Create(50_000m), Quantity.Create(0.01m), 0.00001m, Usdt)])),
        };
        var coordinator = new OrderExecutionCoordinator(gateway);

        Order order = await coordinator.SubmitAsync(intent, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), null, At, CancellationToken.None);

        order.State.Should().Be(OrderState.Filled);
        order.FilledQuantity.Should().Be(0.01m);
        order.ExchangeOrderId.Should().Be("999");
    }

    [Fact]
    public async Task SubmitAsync_LimitOrderOpenNoFills_AcceptsOnly()
    {
        TradeIntent intent = ApprovedIntent();
        var gateway = new FakeOrderGatewayClient
        {
            PlaceOrderHandler = req => Task.FromResult(Ack(req.ClientOrderId, ExchangeOrderStatus.New, 0m)),
        };
        var coordinator = new OrderExecutionCoordinator(gateway);

        Order order = await coordinator.SubmitAsync(
            intent, OrderType.Limit, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), Price.Create(49_000m), At, CancellationToken.None);

        order.State.Should().Be(OrderState.Accepted);
        order.FilledQuantity.Should().Be(0m);
    }

    // ---- Boundary ----

    [Fact]
    public async Task SubmitAsync_UsesTheDeterministicClientOrderIdForTheIntent()
    {
        TradeIntent intent = ApprovedIntent();
        var gateway = new FakeOrderGatewayClient
        {
            PlaceOrderHandler = req => Task.FromResult(Ack(req.ClientOrderId, ExchangeOrderStatus.New, 0m)),
        };
        var coordinator = new OrderExecutionCoordinator(gateway);

        Order order = await coordinator.SubmitAsync(intent, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), null, At, CancellationToken.None);

        order.ClientOrderId.Should().Be(ClientOrderId.FromTradeIntent(intent.Id));
    }

    // ---- Failure ----

    [Fact]
    public async Task SubmitAsync_IntentNotApproved_Throws()
    {
        TradeIntent intent = TradeIntent.Create("TestStrategy", BtcUsdt, TradeSide.Buy, Quantity.Create(0.01m), "Not approved.", At);
        var coordinator = new OrderExecutionCoordinator(new FakeOrderGatewayClient());

        Func<Task> act = async () => await coordinator.SubmitAsync(
            intent, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), null, At, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task SubmitAsync_ExchangeDefinitelyRejects_OrderTransitionsToRejected()
    {
        TradeIntent intent = ApprovedIntent();
        var gateway = new FakeOrderGatewayClient
        {
            PlaceOrderHandler = _ => throw new OrderRejectedException(-2010, "Insufficient balance."),
        };
        var coordinator = new OrderExecutionCoordinator(gateway);

        Order order = await coordinator.SubmitAsync(intent, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), null, At, CancellationToken.None);

        order.State.Should().Be(OrderState.Rejected);
    }

    // ---- Unknown-state resolution (recovery) ----

    [Fact]
    public async Task SubmitAsync_AmbiguousFailureThenOrderNotFound_MarksSubmissionFailed()
    {
        TradeIntent intent = ApprovedIntent();
        var gateway = new FakeOrderGatewayClient
        {
            PlaceOrderHandler = _ => throw new ExchangeRequestException("Timed out."),
            TryGetOrderHandler = (_, _) => Task.FromResult<ExchangeOrderAck?>(null),
        };
        var coordinator = new OrderExecutionCoordinator(gateway);

        Order order = await coordinator.SubmitAsync(intent, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), null, At, CancellationToken.None);

        order.State.Should().Be(OrderState.Failed);
    }

    [Fact]
    public async Task SubmitAsync_AmbiguousFailureButOrderActuallyExists_ReconcilesToAccepted()
    {
        TradeIntent intent = ApprovedIntent();
        var gateway = new FakeOrderGatewayClient
        {
            PlaceOrderHandler = _ => throw new ExchangeRequestException("Timed out."),
            TryGetOrderHandler = (_, id) => Task.FromResult<ExchangeOrderAck?>(Ack(id, ExchangeOrderStatus.New, 0m)),
        };
        var coordinator = new OrderExecutionCoordinator(gateway);

        Order order = await coordinator.SubmitAsync(intent, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), null, At, CancellationToken.None);

        order.State.Should().Be(OrderState.Accepted);
        order.ExchangeOrderId.Should().Be("999");
    }

    [Fact]
    public async Task SubmitAsync_ResolutionQueryAlsoAmbiguous_LeavesOrderSubmittedRatherThanGuessing()
    {
        TradeIntent intent = ApprovedIntent();
        var gateway = new FakeOrderGatewayClient
        {
            PlaceOrderHandler = _ => throw new ExchangeRequestException("Timed out."),
            TryGetOrderHandler = (_, _) => throw new ExchangeRequestException("Still unreachable."),
        };
        var coordinator = new OrderExecutionCoordinator(gateway);

        Order order = await coordinator.SubmitAsync(intent, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), null, At, CancellationToken.None);

        order.State.Should().Be(OrderState.Submitted);
    }

    // ---- Cancellation ----

    [Fact]
    public async Task CancelAsync_Success_ConfirmsCancelled()
    {
        TradeIntent intent = ApprovedIntent();
        var gateway = new FakeOrderGatewayClient
        {
            PlaceOrderHandler = req => Task.FromResult(Ack(req.ClientOrderId, ExchangeOrderStatus.New, 0m)),
            CancelOrderHandler = (_, id) => Task.FromResult(Ack(id, ExchangeOrderStatus.Canceled, 0m)),
        };
        var coordinator = new OrderExecutionCoordinator(gateway);
        Order order = await coordinator.SubmitAsync(intent, OrderType.Limit, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), Price.Create(49_000m), At, CancellationToken.None);

        await coordinator.CancelAsync(order, At, CancellationToken.None);

        order.State.Should().Be(OrderState.Cancelled);
    }

    [Fact]
    public async Task CancelAsync_AmbiguousThenResolvedAsCancelled_Reconciles()
    {
        TradeIntent intent = ApprovedIntent();
        var gateway = new FakeOrderGatewayClient
        {
            PlaceOrderHandler = req => Task.FromResult(Ack(req.ClientOrderId, ExchangeOrderStatus.New, 0m)),
            CancelOrderHandler = (_, _) => throw new ExchangeRequestException("Timed out."),
            TryGetOrderHandler = (_, id) => Task.FromResult<ExchangeOrderAck?>(Ack(id, ExchangeOrderStatus.Canceled, 0m)),
        };
        var coordinator = new OrderExecutionCoordinator(gateway);
        Order order = await coordinator.SubmitAsync(intent, OrderType.Limit, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), Price.Create(49_000m), At, CancellationToken.None);

        await coordinator.CancelAsync(order, At, CancellationToken.None);

        order.State.Should().Be(OrderState.Cancelled);
    }

    // ---- ApplyOrderUpdate (reactive partial-fill reconciliation) ----

    private static OrderUpdateEvent TradeUpdate(Order order, decimal lastQty, decimal cumulativeQty, decimal price) =>
        OrderUpdateEvent.Create(
            At, order.Symbol, order.ClientOrderId.Value, order.Side, ExchangeOrderType.Create("MARKET"),
            cumulativeQty >= order.Quantity.Value ? ExchangeOrderStatus.Filled : ExchangeOrderStatus.PartiallyFilled,
            "TRADE", price, order.Quantity.Value, lastQty, cumulativeQty, price, 999, 0.00001m, Usdt, At);

    [Fact]
    public void ApplyOrderUpdate_TradeExecution_RecordsPartialFill()
    {
        Order order = Order.Create(ClientOrderId.NewId(), TradeIntentId.NewId(), BtcUsdt, TradeSide.Buy, OrderType.Limit, TimeInForce.GoodTilCanceled, Quantity.Create(0.02m), At, Price.Create(49_000m));
        order.MarkSubmitted(At);
        OrderUpdateEvent update = TradeUpdate(order, 0.01m, 0.01m, 49_500m);

        OrderExecutionCoordinator.ApplyOrderUpdate(order, update, At);

        order.State.Should().Be(OrderState.PartiallyFilled);
        order.FilledQuantity.Should().Be(0.01m);
    }

    [Fact]
    public void ApplyOrderUpdate_FullFillAcrossTwoEvents_EndsFilled()
    {
        Order order = Order.Create(ClientOrderId.NewId(), TradeIntentId.NewId(), BtcUsdt, TradeSide.Buy, OrderType.Limit, TimeInForce.GoodTilCanceled, Quantity.Create(0.02m), At, Price.Create(49_000m));
        order.MarkSubmitted(At);

        OrderExecutionCoordinator.ApplyOrderUpdate(order, TradeUpdate(order, 0.01m, 0.01m, 49_500m), At);
        OrderExecutionCoordinator.ApplyOrderUpdate(order, TradeUpdate(order, 0.01m, 0.02m, 49_600m), At);

        order.State.Should().Be(OrderState.Filled);
        order.FilledQuantity.Should().Be(0.02m);
    }

    [Fact]
    public void ApplyOrderUpdate_MismatchedClientOrderId_Throws()
    {
        Order order = Order.Create(ClientOrderId.NewId(), TradeIntentId.NewId(), BtcUsdt, TradeSide.Buy, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.02m), At);
        OrderUpdateEvent update = OrderUpdateEvent.Create(
            At, BtcUsdt, "some-other-id", TradeSide.Buy, ExchangeOrderType.Create("MARKET"), ExchangeOrderStatus.New,
            "NEW", 0m, 0.02m, 0m, 0m, 0m, 999, 0m, null, At);

        Action act = () => OrderExecutionCoordinator.ApplyOrderUpdate(order, update, At);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ApplyOrderUpdate_ExternalCancellation_TransitionsThroughCancelRequestedToCancelled()
    {
        Order order = Order.Create(ClientOrderId.NewId(), TradeIntentId.NewId(), BtcUsdt, TradeSide.Buy, OrderType.Limit, TimeInForce.GoodTilCanceled, Quantity.Create(0.02m), At, Price.Create(49_000m));
        order.MarkSubmitted(At);
        order.Accept(At, "999");
        OrderUpdateEvent update = OrderUpdateEvent.Create(
            At, BtcUsdt, order.ClientOrderId.Value, TradeSide.Buy, ExchangeOrderType.Create("LIMIT"), ExchangeOrderStatus.Canceled,
            "CANCELED", 49_000m, 0.02m, 0m, 0m, 0m, 999, 0m, null, At);

        OrderExecutionCoordinator.ApplyOrderUpdate(order, update, At);

        order.State.Should().Be(OrderState.Cancelled);
    }

    // ---- Concurrency ----

    [Fact]
    public async Task SubmitAsync_ManyDifferentIntentsConcurrently_AllSucceedIndependently()
    {
        var gateway = new FakeOrderGatewayClient
        {
            PlaceOrderHandler = req => Task.FromResult(Ack(req.ClientOrderId, ExchangeOrderStatus.New, 0m)),
        };
        var coordinator = new OrderExecutionCoordinator(gateway);
        List<TradeIntent> intents = [.. Enumerable.Range(0, 25).Select(_ => ApprovedIntent())];

        Order[] orders = await Task.WhenAll(intents.Select(intent =>
            coordinator.SubmitAsync(intent, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), null, At, CancellationToken.None)));

        orders.Should().OnlyContain(o => o.State == OrderState.Accepted);
        orders.Select(o => o.ClientOrderId).Distinct().Should().HaveCount(25);
    }
}
