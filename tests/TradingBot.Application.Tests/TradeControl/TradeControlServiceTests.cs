using TradingBot.Application.Exchange;
using TradingBot.Application.Execution;
using TradingBot.Application.Tests.Execution;
using TradingBot.Application.TradeControl;
using TradingBot.Domain.Account;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Orders;
using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.TradeControl;

/// <summary>Coverage for <see cref="TradeControlService"/>.</summary>
public sealed class TradeControlServiceTests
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

    private static ExchangeOrderAck FilledAck(ClientOrderId clientOrderId, decimal quantity, decimal price) =>
        new("999", clientOrderId, ExchangeOrderStatus.Filled, quantity, [new ExchangeOrderFill(Price.Create(price), Quantity.Create(quantity), 0.00001m, Usdt)], At);

    private static (TradeControlService Sut, FakeOrderGatewayClient Gateway, BotStateMachine BotState, SafetyStateMachine SafetyState) BuildSut()
    {
        var gateway = new FakeOrderGatewayClient { PlaceOrderHandler = req => Task.FromResult(FilledAck(req.ClientOrderId, req.Quantity.Value, 50_000m)) };
        var coordinator = new OrderExecutionCoordinator(gateway);
        var approvalQueue = new TradeApprovalQueue();
        var botState = BotStateMachine.CreateInitializing(At);
        botState.MarkRunning(At);
        var safetyState = SafetyStateMachine.CreateNormal(At);
        var sut = new TradeControlService(coordinator, approvalQueue, botState, safetyState);
        return (sut, gateway, botState, safetyState);
    }

    // ---- Normal: LiveAutonomous submits immediately ----

    [Fact]
    public async Task SubmitOrQueueAsync_LiveAutonomous_SubmitsImmediately()
    {
        (TradeControlService sut, FakeOrderGatewayClient gateway, _, _) = BuildSut();
        TradeIntent intent = ApprovedIntent();

        TradeControlOutcome outcome = await sut.SubmitOrQueueAsync(
            intent, OperatingMode.LiveAutonomous, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), null, At, CancellationToken.None);

        outcome.IsPendingApproval.Should().BeFalse();
        outcome.SubmittedOrder.Should().NotBeNull();
        outcome.SubmittedOrder!.State.Should().Be(OrderState.Filled);
        gateway.PlaceOrderCalls.Should().ContainSingle();
    }

    // ---- Normal: LiveManual queues for approval ----

    [Fact]
    public async Task SubmitOrQueueAsync_LiveManual_QueuesForApproval()
    {
        (TradeControlService sut, FakeOrderGatewayClient gateway, _, _) = BuildSut();
        TradeIntent intent = ApprovedIntent();

        TradeControlOutcome outcome = await sut.SubmitOrQueueAsync(
            intent, OperatingMode.LiveManual, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), null, At, CancellationToken.None);

        outcome.IsPendingApproval.Should().BeTrue();
        outcome.PendingApprovalIntent.Should().Be(intent);
        gateway.PlaceOrderCalls.Should().BeEmpty("nothing may be submitted until an operator approves it");
        sut.GetPendingApprovals().Should().ContainSingle(i => i.Id == intent.Id);
    }

    // ---- Normal: approve/reject workflow ----

    [Fact]
    public async Task ApproveAndSubmitAsync_QueuedIntent_SubmitsAndRemovesFromQueue()
    {
        (TradeControlService sut, FakeOrderGatewayClient gateway, _, _) = BuildSut();
        TradeIntent intent = ApprovedIntent();
        await sut.SubmitOrQueueAsync(
            intent, OperatingMode.LiveManual, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), null, At, CancellationToken.None);

        Order order = await sut.ApproveAndSubmitAsync(intent.Id, At, CancellationToken.None);

        order.State.Should().Be(OrderState.Filled);
        gateway.PlaceOrderCalls.Should().ContainSingle();
        sut.GetPendingApprovals().Should().BeEmpty();
    }

    [Fact]
    public async Task RejectPending_QueuedIntent_DiscardsAndRemovesFromQueue()
    {
        (TradeControlService sut, _, _, _) = BuildSut();
        TradeIntent intent = ApprovedIntent();
        await sut.SubmitOrQueueAsync(
            intent, OperatingMode.LiveManual, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), null, At, CancellationToken.None);

        sut.RejectPending(intent.Id, At, "operator declined");

        intent.State.Should().Be(TradeIntentState.Discarded);
        sut.GetPendingApprovals().Should().BeEmpty();
    }

    // ---- Boundary/failure: unsupported mode or unapproved intent ----

    [Fact]
    public async Task SubmitOrQueueAsync_SimulationMode_Throws()
    {
        (TradeControlService sut, _, _, _) = BuildSut();
        TradeIntent intent = ApprovedIntent();

        Func<Task> act = () => sut.SubmitOrQueueAsync(
            intent, OperatingMode.Simulation, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), null, At, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task SubmitOrQueueAsync_IntentNotRiskApproved_Throws()
    {
        (TradeControlService sut, _, _, _) = BuildSut();
        TradeIntent unapproved = TradeIntent.Create("TestStrategy", BtcUsdt, TradeSide.Buy, Quantity.Create(0.01m), "Test.", At, Price.Create(50_000m));

        Func<Task> act = () => sut.SubmitOrQueueAsync(
            unapproved, OperatingMode.LiveAutonomous, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), null, At, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    // ---- Pause/Resume ----

    [Fact]
    public void Pause_TransitionsBotStateMachine()
    {
        (TradeControlService sut, _, BotStateMachine botState, _) = BuildSut();

        sut.Pause(At, "operator paused");

        botState.State.Should().Be(BotOperationalState.Paused);
    }

    [Fact]
    public void Resume_AfterPause_ReturnsToRunning()
    {
        (TradeControlService sut, _, BotStateMachine botState, _) = BuildSut();
        sut.Pause(At, "operator paused");

        sut.Resume(At);

        botState.State.Should().Be(BotOperationalState.Running);
    }

    // ---- Controlled close ----

    [Fact]
    public async Task ControlledCloseAsync_LongPosition_SellsFullQuantity()
    {
        (TradeControlService sut, FakeOrderGatewayClient gateway, _, _) = BuildSut();
        Position position = Position.Open(BtcUsdt, PositionSide.Long, Quantity.Create(0.5m), Price.Create(48_000m), At);

        Order order = await sut.ControlledCloseAsync(position, Price.Create(51_000m), At, CancellationToken.None);

        order.Side.Should().Be(TradeSide.Sell);
        order.Quantity.Value.Should().Be(0.5m);
        gateway.PlaceOrderCalls.Should().ContainSingle(r => r.Side == TradeSide.Sell && r.Quantity.Value == 0.5m);
    }

    [Fact]
    public async Task ControlledCloseAsync_ShortPosition_BuysFullQuantity()
    {
        (TradeControlService sut, FakeOrderGatewayClient gateway, _, _) = BuildSut();
        Position position = Position.Open(BtcUsdt, PositionSide.Short, Quantity.Create(0.5m), Price.Create(52_000m), At);

        Order order = await sut.ControlledCloseAsync(position, Price.Create(51_000m), At, CancellationToken.None);

        order.Side.Should().Be(TradeSide.Buy);
        gateway.PlaceOrderCalls.Should().ContainSingle(r => r.Side == TradeSide.Buy);
    }

    // ---- Emergency stop ----

    [Fact]
    public async Task TriggerEmergencyStopAsync_LatchesBothStateMachines()
    {
        (TradeControlService sut, _, BotStateMachine botState, SafetyStateMachine safetyState) = BuildSut();

        await sut.TriggerEmergencyStopAsync([], [], At, "operator triggered", CancellationToken.None);

        botState.State.Should().Be(BotOperationalState.EmergencyStopped);
        safetyState.State.Should().Be(SafetyState.EmergencyStopped);
    }

    [Fact]
    public async Task TriggerEmergencyStopAsync_CancelsOpenOrdersAndClosesOpenPositions()
    {
        (TradeControlService sut, FakeOrderGatewayClient gateway, _, _) = BuildSut();
        gateway.CancelOrderHandler = (symbol, clientOrderId) => Task.FromResult(new ExchangeOrderAck("999", clientOrderId, ExchangeOrderStatus.Canceled, 0m, [], At));

        Order openOrder = Order.Create(ClientOrderId.NewId(), TradeIntentId.NewId(), BtcUsdt, TradeSide.Buy, OrderType.Limit, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), At, Price.Create(49_000m));
        openOrder.MarkSubmitted(At);
        openOrder.Accept(At, "test");

        Position openPosition = Position.Open(BtcUsdt, PositionSide.Long, Quantity.Create(0.2m), Price.Create(48_000m), At);

        EmergencyStopResult result = await sut.TriggerEmergencyStopAsync(
            [openOrder], [(openPosition, Price.Create(51_000m))], At, "operator triggered", CancellationToken.None);

        result.CancelledOrders.Should().ContainSingle();
        result.CancelFailures.Should().BeEmpty();
        result.ClosingOrders.Should().ContainSingle();
        result.CloseFailures.Should().BeEmpty();
    }

    [Fact]
    public async Task TriggerEmergencyStopAsync_OneCancelFails_StillAttemptsTheRest()
    {
        (TradeControlService sut, _, _, _) = BuildSut();

        // Already-filled orders cannot be cancelled — Order.RequestCancel throws
        // InvalidOperationException, the realistic failure mode for a cancel attempt (unlike
        // ExchangeRequestException, which OrderExecutionCoordinator.CancelAsync already resolves
        // internally rather than letting it propagate).
        Order alreadyFilledOrder = Order.Create(ClientOrderId.NewId(), TradeIntentId.NewId(), BtcUsdt, TradeSide.Buy, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), At);
        alreadyFilledOrder.MarkSubmitted(At);
        alreadyFilledOrder.Accept(At, "test");
        alreadyFilledOrder.RecordFill(Fill.Create(alreadyFilledOrder.Id, Price.Create(50_000m), Quantity.Create(0.01m), 0.00001m, Usdt, isMaker: false, At), At);

        Position openPosition = Position.Open(BtcUsdt, PositionSide.Long, Quantity.Create(0.2m), Price.Create(48_000m), At);

        EmergencyStopResult result = await sut.TriggerEmergencyStopAsync(
            [alreadyFilledOrder], [(openPosition, Price.Create(51_000m))], At, "operator triggered", CancellationToken.None);

        result.CancelledOrders.Should().BeEmpty();
        result.CancelFailures.Should().ContainSingle();
        result.ClosingOrders.Should().ContainSingle("a cancel failure must not stop position closing from being attempted");
    }

    // ---- Concurrency ----

    [Fact]
    public async Task SubmitOrQueueAsync_ManyParallelLiveManualIntents_AllQueuedWithoutCorruption()
    {
        (TradeControlService sut, _, _, _) = BuildSut();
        List<TradeIntent> intents = [.. Enumerable.Range(0, 20).Select(_ => ApprovedIntent())];

        await Task.WhenAll(intents.Select(intent => sut.SubmitOrQueueAsync(
            intent, OperatingMode.LiveManual, OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(0.01m), null, At, CancellationToken.None)));

        sut.GetPendingApprovals().Should().HaveCount(20);
    }
}
