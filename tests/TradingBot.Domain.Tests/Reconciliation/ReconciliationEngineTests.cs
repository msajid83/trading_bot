using TradingBot.Domain.Account;
using TradingBot.Domain.Orders;
using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Reconciliation;
using TradingBot.Domain.Safety;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Reconciliation;

/// <summary>
/// Coverage for <see cref="ReconciliationEngine"/>. <see cref="BuildContext"/> assembles a
/// context with one local order that exactly agrees with the exchange; every other test perturbs
/// exactly one input to isolate the mismatch category under test.
/// </summary>
public sealed class ReconciliationEngineTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Asset Usdt = Asset.Create("USDT");
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static Order AcceptedLocalOrder(ClientOrderId? clientOrderId = null, decimal quantity = 1m, decimal filled = 0m)
    {
        Order order = Order.Create(
            clientOrderId ?? ClientOrderId.Create("local-1"), TradeIntentId.NewId(), BtcUsdt, TradeSide.Buy,
            OrderType.Market, TimeInForce.GoodTilCanceled, Quantity.Create(quantity), At);
        order.MarkSubmitted(At);
        order.Accept(At, "9999");

        if (filled > 0m)
        {
            order.RecordFill(Fill.Create(order.Id, Price.Create(100m), Quantity.Create(filled), 0m, Usdt, isMaker: false, At), At);
        }

        return order;
    }

    private static OrderRecord MatchingExchangeOrder(
        Order local, ExchangeOrderStatus status, decimal executedQuantity, decimal price = 100m) =>
        OrderRecord.Create(
            local.Symbol, 9999, local.ClientOrderId.Value, local.Side, ExchangeOrderType.Create("MARKET"), status,
            price, local.Quantity.Value, executedQuantity, At, At);

    private static ReconciliationContext BuildContext(
        IReadOnlyList<Order>? localOrders = null,
        IReadOnlyList<OrderRecord>? exchangeOrders = null,
        IReadOnlyList<Position>? localPositions = null,
        bool isStartupReconciliation = false,
        bool previousShutdownWasUnclean = false,
        IReadOnlyDictionary<Asset, decimal>? expectedBalances = null,
        IReadOnlyList<AccountBalance>? exchangeBalances = null,
        SafetyStateMachine? safetyMachine = null)
    {
        Order order = AcceptedLocalOrder();
        return new ReconciliationContext(
            localOrders ?? [order],
            exchangeOrders ?? [MatchingExchangeOrder(order, ExchangeOrderStatus.New, 0m)],
            localPositions ?? [],
            At,
            isStartupReconciliation,
            previousShutdownWasUnclean,
            expectedBalances,
            exchangeBalances,
            safetyMachine);
    }

    // ---- Normal path ----

    [Fact]
    public void Evaluate_LocalAndExchangeAgree_NoMismatches()
    {
        ReconciliationReport report = ReconciliationEngine.Evaluate(BuildContext());

        report.IsClean.Should().BeTrue();
        report.SystemHaltRequired.Should().BeFalse();
    }

    // ---- Missing exchange order ----

    [Fact]
    public void Evaluate_LocalOrderNotOnExchange_ReportsMissingExchangeOrderRequiringReview()
    {
        Order local = AcceptedLocalOrder();
        ReconciliationReport report = ReconciliationEngine.Evaluate(BuildContext(localOrders: [local], exchangeOrders: []));

        report.Mismatches.Should().ContainSingle(m => m.Kind == MismatchKind.MissingExchangeOrder && !m.AutoResolvable);
        report.SystemHaltRequired.Should().BeTrue();
    }

    // ---- Order state mismatch ----

    [Fact]
    public void Evaluate_ExchangeReportsFilledButLocalStillAccepted_ReportsOrderStateMismatch()
    {
        Order local = AcceptedLocalOrder();
        OrderRecord exchange = MatchingExchangeOrder(local, ExchangeOrderStatus.Filled, local.Quantity.Value);

        ReconciliationReport report = ReconciliationEngine.Evaluate(BuildContext(localOrders: [local], exchangeOrders: [exchange]));

        report.Mismatches.Should().ContainSingle(m => m.Kind == MismatchKind.OrderStateMismatch && m.AutoResolvable);
        report.SystemHaltRequired.Should().BeFalse();
    }

    // ---- Order quantity mismatch ----

    [Fact]
    public void Evaluate_ExecutedQuantityDiffersFromLocal_ReportsOrderQuantityMismatch()
    {
        Order local = AcceptedLocalOrder();
        OrderRecord exchange = MatchingExchangeOrder(local, ExchangeOrderStatus.PartiallyFilled, 0.5m);

        ReconciliationReport report = ReconciliationEngine.Evaluate(BuildContext(localOrders: [local], exchangeOrders: [exchange]));

        report.Mismatches.Should().ContainSingle(m => m.Kind == MismatchKind.OrderQuantityMismatch && m.AutoResolvable);
    }

    // ---- Missing local order (external trade detection) ----

    [Fact]
    public void Evaluate_ExternalOrderWithNoLocalPosition_ReportsExternalTradeWithNoPositionImpact()
    {
        OrderRecord external = OrderRecord.Create(
            BtcUsdt, 5555, "external-1", TradeSide.Buy, ExchangeOrderType.Create("MARKET"), ExchangeOrderStatus.Filled,
            100m, 1m, 1m, At, At);

        ReconciliationReport report = ReconciliationEngine.Evaluate(BuildContext(localOrders: [], exchangeOrders: [external]));

        ReconciliationMismatch mismatch = report.Mismatches.Should().ContainSingle().Which;
        mismatch.Kind.Should().Be(MismatchKind.MissingLocalOrder);
        mismatch.Source.Should().Be(TradeSource.External);
        mismatch.PositionAdjustment.Should().BeNull();
        mismatch.AutoResolvable.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_ExternalBuyOnLongPosition_ComputesIncreaseCostBasisAdjustment()
    {
        Position position = Position.Open(BtcUsdt, PositionSide.Long, Quantity.Create(1m), Price.Create(100m), At);
        OrderRecord external = OrderRecord.Create(
            BtcUsdt, 5555, "external-1", TradeSide.Buy, ExchangeOrderType.Create("MARKET"), ExchangeOrderStatus.Filled,
            110m, 1m, 1m, At, At);

        ReconciliationReport report = ReconciliationEngine.Evaluate(
            BuildContext(localOrders: [], exchangeOrders: [external], localPositions: [position]));

        ReconciliationMismatch mismatch = report.Mismatches.Should().ContainSingle().Which;
        mismatch.PositionAdjustment.Should().NotBeNull();
        mismatch.PositionAdjustment!.NewQuantity!.Value.Value.Should().Be(2m);
        mismatch.PositionAdjustment.AverageEntryPrice.Value.Should().Be(105m);
        mismatch.Action.Should().Be(ReconciliationAction.AdjustPositionCostBasis);
    }

    [Fact]
    public void Evaluate_ExternalSellOnLongPosition_ComputesRealizedPnlAdjustment()
    {
        Position position = Position.Open(BtcUsdt, PositionSide.Long, Quantity.Create(2m), Price.Create(100m), At);
        OrderRecord external = OrderRecord.Create(
            BtcUsdt, 5555, "external-1", TradeSide.Sell, ExchangeOrderType.Create("MARKET"), ExchangeOrderStatus.Filled,
            110m, 1m, 1m, At, At);

        ReconciliationReport report = ReconciliationEngine.Evaluate(
            BuildContext(localOrders: [], exchangeOrders: [external], localPositions: [position]));

        ReconciliationMismatch mismatch = report.Mismatches.Should().ContainSingle().Which;
        mismatch.PositionAdjustment!.NewQuantity!.Value.Value.Should().Be(1m);
        mismatch.PositionAdjustment.RealizedPnlDelta.Should().Be(10m);
    }

    [Fact]
    public void Evaluate_ExternalFillExceedsPositionQuantity_RequiresManualReview()
    {
        Position position = Position.Open(BtcUsdt, PositionSide.Long, Quantity.Create(1m), Price.Create(100m), At);
        OrderRecord external = OrderRecord.Create(
            BtcUsdt, 5555, "external-1", TradeSide.Sell, ExchangeOrderType.Create("MARKET"), ExchangeOrderStatus.Filled,
            110m, 5m, 5m, At, At);

        ReconciliationReport report = ReconciliationEngine.Evaluate(
            BuildContext(localOrders: [], exchangeOrders: [external], localPositions: [position]));

        ReconciliationMismatch mismatch = report.Mismatches.Should().ContainSingle().Which;
        mismatch.AutoResolvable.Should().BeFalse();
        mismatch.Action.Should().Be(ReconciliationAction.RequireManualReview);
        report.SystemHaltRequired.Should().BeTrue();
    }

    // ---- Balance mismatch ----

    [Fact]
    public void Evaluate_ExpectedBalanceMatchesExchange_NoMismatch()
    {
        var expected = new Dictionary<Asset, decimal> { [Usdt] = 1000m };
        var exchangeBalances = new List<AccountBalance> { AccountBalance.Create(Usdt, 1000m, 0m) };

        ReconciliationReport report = ReconciliationEngine.Evaluate(
            BuildContext(expectedBalances: expected, exchangeBalances: exchangeBalances));

        report.Mismatches.Should().NotContain(m => m.Kind == MismatchKind.BalanceMismatch);
    }

    [Fact]
    public void Evaluate_ExpectedBalanceDiffersFromExchange_ReportsBalanceMismatch()
    {
        var expected = new Dictionary<Asset, decimal> { [Usdt] = 1000m };
        var exchangeBalances = new List<AccountBalance> { AccountBalance.Create(Usdt, 950m, 0m) };

        ReconciliationReport report = ReconciliationEngine.Evaluate(
            BuildContext(expectedBalances: expected, exchangeBalances: exchangeBalances));

        ReconciliationMismatch mismatch = report.Mismatches.Should().ContainSingle(m => m.Kind == MismatchKind.BalanceMismatch).Which;
        mismatch.Asset.Should().Be(Usdt);
        mismatch.Symbol.Should().BeNull();
    }

    [Fact]
    public void Evaluate_NoExpectedBalancesSupplied_SkipsBalanceCheck()
    {
        ReconciliationReport report = ReconciliationEngine.Evaluate(BuildContext());

        report.Mismatches.Should().NotContain(m => m.Kind == MismatchKind.BalanceMismatch);
    }

    // ---- Crash recovery escalation ----

    [Fact]
    public void Evaluate_StartupWithUncleanShutdown_EscalatesEvenAnAutoResolvableMismatch()
    {
        Order local = AcceptedLocalOrder();
        OrderRecord exchange = MatchingExchangeOrder(local, ExchangeOrderStatus.Filled, local.Quantity.Value);

        ReconciliationReport report = ReconciliationEngine.Evaluate(BuildContext(
            localOrders: [local], exchangeOrders: [exchange], isStartupReconciliation: true, previousShutdownWasUnclean: true));

        report.Mismatches.Should().ContainSingle(m => m.AutoResolvable);
        report.SystemHaltRequired.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_StartupWithCleanShutdown_AutoResolvableMismatchDoesNotEscalate()
    {
        Order local = AcceptedLocalOrder();
        OrderRecord exchange = MatchingExchangeOrder(local, ExchangeOrderStatus.Filled, local.Quantity.Value);

        ReconciliationReport report = ReconciliationEngine.Evaluate(BuildContext(
            localOrders: [local], exchangeOrders: [exchange], isStartupReconciliation: true, previousShutdownWasUnclean: false));

        report.SystemHaltRequired.Should().BeFalse();
    }

    [Fact]
    public void Evaluate_NotStartupReconciliation_UncleanShutdownFlagIsIgnored()
    {
        Order local = AcceptedLocalOrder();
        OrderRecord exchange = MatchingExchangeOrder(local, ExchangeOrderStatus.Filled, local.Quantity.Value);

        ReconciliationReport report = ReconciliationEngine.Evaluate(BuildContext(
            localOrders: [local], exchangeOrders: [exchange], isStartupReconciliation: false, previousShutdownWasUnclean: true));

        report.SystemHaltRequired.Should().BeFalse();
    }

    // ---- SafetyStateMachine integration ----

    [Fact]
    public void Evaluate_SystemHaltRequiredWithSafetyMachine_HaltsWithUnresolvedReconciliationMismatchTrigger()
    {
        Order local = AcceptedLocalOrder();
        SafetyStateMachine machine = SafetyStateMachine.CreateNormal(At);

        ReconciliationEngine.Evaluate(BuildContext(localOrders: [local], exchangeOrders: [], safetyMachine: machine));

        machine.State.Should().Be(SafetyState.Halted);
    }

    [Fact]
    public void Evaluate_SafetyMachineAlreadyHalted_DoesNotThrow()
    {
        Order local = AcceptedLocalOrder();
        SafetyStateMachine machine = SafetyStateMachine.CreateNormal(At);
        machine.Halt(SafetyTrigger.ManualEmergencyStop, At);

        Action act = () => ReconciliationEngine.Evaluate(BuildContext(localOrders: [local], exchangeOrders: [], safetyMachine: machine));

        act.Should().NotThrow();
        machine.State.Should().Be(SafetyState.Halted);
    }

    // ---- Recovery ----

    [Fact]
    public void Evaluate_AfterLocalStateCorrected_SubsequentPassIsClean()
    {
        Order local = AcceptedLocalOrder();
        OrderRecord exchange = MatchingExchangeOrder(local, ExchangeOrderStatus.Filled, local.Quantity.Value);

        ReconciliationReport firstPass = ReconciliationEngine.Evaluate(BuildContext(localOrders: [local], exchangeOrders: [exchange]));
        firstPass.Mismatches.Should().ContainSingle(m => m.Kind == MismatchKind.OrderStateMismatch);

        // Simulate applying the recommended correction: record the fill reconciliation found was missing.
        local.RecordFill(Fill.Create(local.Id, Price.Create(100m), local.Quantity, 0m, Usdt, isMaker: false, At), At);

        ReconciliationReport secondPass = ReconciliationEngine.Evaluate(BuildContext(localOrders: [local], exchangeOrders: [exchange]));

        secondPass.IsClean.Should().BeTrue();
    }

    // ---- Concurrency ----

    [Fact]
    public void Evaluate_ManyIndependentContextsConcurrently_ProducesConsistentResults()
    {
        var contexts = Enumerable.Range(0, 50).Select(_ => BuildContext()).ToList();
        var reports = new ReconciliationReport[contexts.Count];

        Parallel.For(0, contexts.Count, i => reports[i] = ReconciliationEngine.Evaluate(contexts[i]));

        reports.Should().OnlyContain(r => r.IsClean);
    }
}
