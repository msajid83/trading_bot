using TradingBot.Domain.Account;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Candles;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Exchange;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using TradingBot.Domain.Risk;
using TradingBot.Domain.Safety;
using TradingBot.Domain.Signals;
using TradingBot.Domain.Tests.Indicators;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Risk;

/// <summary>
/// Coverage for <see cref="PreTradeRiskEngine"/>, the concrete implementation of the master
/// prompt's "the risk engine is final authority for every order" rule. <see cref="BuildContext"/>
/// assembles a context that clears all twelve checks; every failure test perturbs exactly one
/// input to isolate the check under test, mirroring the "collect every violation, not just the
/// first" discipline the engine itself uses.
/// </summary>
public sealed class PreTradeRiskEngineTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Asset Usdt = Asset.Create("USDT");
    private static readonly Asset Btc = Asset.Create("BTC");

    private static List<Candle> ValidCandles() => CandleFixture.FromCloses([100m, 100m, 100m]);

    private static readonly Instant EvaluatedAt = CandleFixture.At(3);

    private static TradeIntent ValidIntent(
        TradeSide side = TradeSide.Buy, decimal entry = 100m, decimal stop = 99m, decimal target = 102m, decimal quantity = 1m) =>
        TradeIntent.Create(
            "TestStrategy", BtcUsdt, side, Quantity.Create(quantity), "Test rationale.", EvaluatedAt,
            Price.Create(entry), Price.Create(stop), Price.Create(target));

    private static ExchangeSymbolInfo ValidSymbolInfo() => ExchangeSymbolInfo.Create(
        BtcUsdt, SymbolTradingStatus.Trading, Btc, 8, Usdt, 8, isSpotTradingAllowed: true,
        PriceFilter.Create(0.01m, 0m, 0m),
        LotSizeFilter.Create(0.0001m, 0m, 0m),
        NotionalFilter.Create(1m, 0m, applyMinToMarket: true, applyMaxToMarket: false));

    private static AccountSnapshot ValidAccount() => AccountSnapshot.Create(
        AccountPermissions.Create(canTrade: true, canWithdraw: false, canDeposit: true, []),
        [AccountBalance.Create(Usdt, free: 100_000m, locked: 0m), AccountBalance.Create(Btc, free: 10m, locked: 0m)],
        makerCommissionRate: 0.001m, takerCommissionRate: 0.001m, updateTimeUtc: EvaluatedAt);

    private static List<OrderBookLevel> TightBids() => [OrderBookLevel.Create(99.99m, 10m)];

    private static List<OrderBookLevel> TightAsks() => [OrderBookLevel.Create(100.01m, 10m)];

    private static MarketRegimeClassification TrendingRegime() =>
        new(MarketRegime.Trending, SignalDirection.Bullish, Percentage.FromPercent(80m), EvaluatedAt, "Trending up.");

    private static TradingPolicy ValidPolicy() => TradingPolicy.Create(
        SafetyCeilings.Default, OperatingMode.Simulation, liveTradingEnabled: false, futuresEnabled: false,
        Percentage.FromPercent(2m), Percentage.FromPercent(5m), maxOpenPositions: 10, maxOrderNotional: 10_000m,
        allowedSymbols: [BtcUsdt]);

    private static PreTradeRiskContext BuildContext(
        TradeIntent? intent = null,
        BotOperationalState botState = BotOperationalState.Running,
        SafetyState safetyState = SafetyState.Normal,
        ExchangeSymbolInfo? symbolInfo = null,
        AccountSnapshot? account = null,
        IReadOnlyList<OrderBookLevel>? bids = null,
        IReadOnlyList<OrderBookLevel>? asks = null,
        IReadOnlyList<Candle>? candles = null,
        MarketRegimeClassification? regime = null,
        IReadOnlyList<Position>? openPositions = null,
        IReadOnlyList<TradeIntent>? pendingIntents = null,
        TradingSchedule? schedule = null,
        PreTradeRiskParameters? parameters = null,
        Instant? evaluatedAtUtc = null,
        bool includeSymbolInfo = true,
        bool includeAccount = true,
        bool includeBids = true,
        bool includeAsks = true,
        bool includeCandles = true,
        bool includeRegime = true) => new(
            intent ?? ValidIntent(),
            evaluatedAtUtc ?? EvaluatedAt,
            botState,
            safetyState,
            ValidPolicy(),
            SafetyCeilings.Default,
            parameters ?? PreTradeRiskParameters.Default,
            includeSymbolInfo ? symbolInfo ?? ValidSymbolInfo() : null,
            includeAccount ? account ?? ValidAccount() : null,
            includeBids ? bids ?? TightBids() : null,
            includeAsks ? asks ?? TightAsks() : null,
            includeCandles ? candles ?? ValidCandles() : null,
            null,
            includeRegime ? regime ?? TrendingRegime() : null,
            openPositions,
            pendingIntents,
            schedule);

    // ---- Normal path ----

    [Fact]
    public void Evaluate_AllChecksPass_ApprovesAndTransitionsIntent()
    {
        PreTradeRiskContext context = BuildContext();

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Outcome.Should().Be(RiskDecisionOutcome.Approved);
        evaluation.Outcomes.Should().HaveCount(12);
        evaluation.Outcomes.Should().OnlyContain(o => o.Passed);
        context.Intent.State.Should().Be(TradeIntentState.Approved);
    }

    [Fact]
    public void Evaluate_RewardToRiskExactlyAtMinimum_Passes()
    {
        // risk=1, reward=1.2 -> ratio exactly 1.2, the default minimum (inclusive).
        TradeIntent intent = ValidIntent(stop: 99m, target: 101.2m);
        PreTradeRiskContext context = BuildContext(intent: intent);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        RiskCheckOutcome rewardToRisk = evaluation.Outcomes.Single(o => o.Kind == PreTradeRiskCheckKind.RewardToRisk);
        rewardToRisk.Passed.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_RewardToRiskJustBelowMinimum_RejectsWithInsufficientRewardToRisk()
    {
        TradeIntent intent = ValidIntent(stop: 99m, target: 101.19m);
        PreTradeRiskContext context = BuildContext(intent: intent);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Outcome.Should().Be(RiskDecisionOutcome.Rejected);
        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.InsufficientRewardToRisk);
    }

    // ---- Readiness ----

    [Fact]
    public void Evaluate_BotNotRunning_RejectsWithTradingHalted()
    {
        PreTradeRiskContext context = BuildContext(botState: BotOperationalState.Paused);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Outcome.Should().Be(RiskDecisionOutcome.Rejected);
        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.TradingHalted);
    }

    [Fact]
    public void Evaluate_SafetyStateNotNormal_RejectsWithTradingHalted()
    {
        PreTradeRiskContext context = BuildContext(safetyState: SafetyState.Halted);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.TradingHalted);
    }

    // ---- Freshness ----

    [Fact]
    public void Evaluate_IntentOlderThanMaxAge_RejectsWithStaleMarketData()
    {
        TradeIntent intent = TradeIntent.Create(
            "TestStrategy", BtcUsdt, TradeSide.Buy, Quantity.Create(1m), "Old intent.",
            createdAtUtc: CandleFixture.At(-10), referencePrice: Price.Create(100m),
            stopLossPrice: Price.Create(99m), takeProfitPrice: Price.Create(102m));
        PreTradeRiskContext context = BuildContext(intent: intent);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.StaleMarketData);
    }

    [Fact]
    public void Evaluate_NoCandlesSupplied_RejectsWithDataUnavailable()
    {
        PreTradeRiskContext context = BuildContext(includeCandles: false);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.DataUnavailable);
    }

    [Fact]
    public void Evaluate_StaleCandle_RejectsWithStaleMarketData()
    {
        List<Candle> staleCandles = CandleFixture.FromCloses([100m]); // closes at minute 1, evaluated at minute 3 + 10 min
        PreTradeRiskContext context = BuildContext(candles: staleCandles, evaluatedAtUtc: CandleFixture.At(20));
        // Also push the intent's own CreatedAtUtc out to avoid tripping the intent-age check first.
        TradeIntent intent = TradeIntent.Create(
            "TestStrategy", BtcUsdt, TradeSide.Buy, Quantity.Create(1m), "Test.",
            createdAtUtc: CandleFixture.At(20), referencePrice: Price.Create(100m),
            stopLossPrice: Price.Create(99m), takeProfitPrice: Price.Create(102m));
        context = context with { Intent = intent };

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.StaleMarketData);
    }

    // ---- Filters ----

    [Fact]
    public void Evaluate_NoSymbolInfo_RejectsWithDataUnavailable()
    {
        PreTradeRiskContext context = BuildContext(includeSymbolInfo: false);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.DataUnavailable);
    }

    [Fact]
    public void Evaluate_SymbolNotTradable_RejectsWithDisallowedInstrument()
    {
        ExchangeSymbolInfo halted = ExchangeSymbolInfo.Create(
            BtcUsdt, SymbolTradingStatus.Create("BREAK"), Btc, 8, Usdt, 8, isSpotTradingAllowed: true,
            PriceFilter.Create(0.01m, 0m, 0m), LotSizeFilter.Create(0.0001m, 0m, 0m), NotionalFilter.Create(1m, 0m, true, false));
        PreTradeRiskContext context = BuildContext(symbolInfo: halted);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.DisallowedInstrument);
    }

    [Fact]
    public void Evaluate_PriceViolatesFilter_RejectsWithInvalidOrderParameters()
    {
        ExchangeSymbolInfo tightFilter = ExchangeSymbolInfo.Create(
            BtcUsdt, SymbolTradingStatus.Trading, Btc, 8, Usdt, 8, isSpotTradingAllowed: true,
            PriceFilter.Create(200m, 0m, 0m), LotSizeFilter.Create(0.0001m, 0m, 0m), NotionalFilter.Create(1m, 0m, true, false));
        PreTradeRiskContext context = BuildContext(symbolInfo: tightFilter);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.InvalidOrderParameters);
    }

    // ---- Balance ----

    [Fact]
    public void Evaluate_InsufficientBalance_RejectsWithInsufficientBalance()
    {
        AccountSnapshot poorAccount = AccountSnapshot.Create(
            AccountPermissions.Create(true, false, true, []),
            [AccountBalance.Create(Usdt, free: 1m, locked: 0m)],
            0.001m, 0.001m, EvaluatedAt);
        PreTradeRiskContext context = BuildContext(account: poorAccount);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.InsufficientBalance);
    }

    [Fact]
    public void Evaluate_NoAccountSnapshot_RejectsWithDataUnavailable()
    {
        PreTradeRiskContext context = BuildContext(includeAccount: false);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.DataUnavailable);
    }

    // ---- Notional ----

    [Fact]
    public void Evaluate_NotionalExceedsCeiling_RejectsWithExceedsNotionalLimit()
    {
        TradeIntent intent = ValidIntent(entry: 100m, stop: 99m, target: 102m, quantity: 1000m);
        PreTradeRiskContext context = BuildContext(intent: intent);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.ExceedsNotionalLimit);
    }

    // ---- Spread ----

    [Fact]
    public void Evaluate_NoOrderBook_RejectsWithDataUnavailable()
    {
        PreTradeRiskContext context = BuildContext(includeBids: false, includeAsks: false);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.DataUnavailable);
    }

    [Fact]
    public void Evaluate_SpreadTooWide_RejectsWithExcessiveSpread()
    {
        PreTradeRiskContext context = BuildContext(bids: [OrderBookLevel.Create(90m, 10m)], asks: [OrderBookLevel.Create(110m, 10m)]);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.ExcessiveSpread);
    }

    // ---- Slippage ----

    [Fact]
    public void Evaluate_InsufficientBookDepth_RejectsWithExcessiveSlippage()
    {
        PreTradeRiskContext context = BuildContext(asks: [OrderBookLevel.Create(100.01m, 0.1m)]);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.ExcessiveSlippage);
    }

    // ---- Reward to risk / expected net edge ----

    [Fact]
    public void Evaluate_IntentMissingStopOrTarget_RejectsWithDataUnavailable()
    {
        TradeIntent intent = TradeIntent.Create(
            "TestStrategy", BtcUsdt, TradeSide.Buy, Quantity.Create(1m), "No stop.", EvaluatedAt, Price.Create(100m));
        PreTradeRiskContext context = BuildContext(intent: intent);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.DataUnavailable);
    }

    [Fact]
    public void Evaluate_NegativeExpectedEdgeAfterCosts_RejectsWithNegativeExpectedEdge()
    {
        // Tiny reward relative to a wide (but still filter-passing) spread makes net edge negative.
        TradeIntent intent = ValidIntent(stop: 99.9m, target: 100.2m);
        List<OrderBookLevel> wideBids = [OrderBookLevel.Create(99.75m, 10m)];
        List<OrderBookLevel> wideAsks = [OrderBookLevel.Create(100.25m, 10m)];
        PreTradeRiskContext context = BuildContext(intent: intent, bids: wideBids, asks: wideAsks);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.NegativeExpectedEdge);
    }

    // ---- Duplicate ----

    [Fact]
    public void Evaluate_OpenPositionSameDirectionExists_RejectsWithDuplicateTrade()
    {
        Position openLong = Position.Open(BtcUsdt, PositionSide.Long, Quantity.Create(1m), Price.Create(100m), EvaluatedAt);
        PreTradeRiskContext context = BuildContext(openPositions: [openLong]);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.DuplicateTrade);
    }

    [Fact]
    public void Evaluate_OpenPositionOppositeDirection_DoesNotTriggerDuplicateCheck()
    {
        Position openShort = Position.Open(BtcUsdt, PositionSide.Short, Quantity.Create(1m), Price.Create(100m), EvaluatedAt);
        PreTradeRiskContext context = BuildContext(openPositions: [openShort]);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        RiskCheckOutcome duplicate = evaluation.Outcomes.Single(o => o.Kind == PreTradeRiskCheckKind.Duplicate);
        duplicate.Passed.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_PendingIntentSameSymbolAndSide_RejectsWithDuplicateTrade()
    {
        TradeIntent other = ValidIntent();
        PreTradeRiskContext context = BuildContext(pendingIntents: [other]);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.DuplicateTrade);
    }

    // ---- Schedule ----

    [Fact]
    public void Evaluate_WithinBlackoutWindow_RejectsWithOutsideTradingSchedule()
    {
        DayOfWeek day = EvaluatedAt.Value.DayOfWeek;
        TimeSpan timeOfDay = EvaluatedAt.Value.TimeOfDay;
        TradingSchedule schedule = TradingSchedule.Create(
            [TradingBlackoutWindow.Create(day, timeOfDay - TimeSpan.FromMinutes(1), timeOfDay + TimeSpan.FromMinutes(1))]);
        PreTradeRiskContext context = BuildContext(schedule: schedule);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.OutsideTradingSchedule);
    }

    [Fact]
    public void Evaluate_NoScheduleConfigured_TreatsAsUnrestricted()
    {
        PreTradeRiskContext context = BuildContext(schedule: null);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        RiskCheckOutcome scheduleOutcome = evaluation.Outcomes.Single(o => o.Kind == PreTradeRiskCheckKind.Schedule);
        scheduleOutcome.Passed.Should().BeTrue();
    }

    // ---- Volatility ----

    [Fact]
    public void Evaluate_NoRegimeSupplied_RejectsWithDataUnavailable()
    {
        PreTradeRiskContext context = BuildContext(includeRegime: false);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.DataUnavailable);
    }

    [Fact]
    public void Evaluate_AbnormalRegime_RejectsWithExcessiveVolatility()
    {
        MarketRegimeClassification abnormal = new(MarketRegime.Abnormal, null, Percentage.FromPercent(90m), EvaluatedAt, "Bad data.");
        PreTradeRiskContext context = BuildContext(regime: abnormal);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.ExcessiveVolatility);
    }

    [Fact]
    public void Evaluate_HighConfidenceVolatileRegime_RejectsWithExcessiveVolatility()
    {
        MarketRegimeClassification volatile_ = new(MarketRegime.Volatile, null, Percentage.FromPercent(90m), EvaluatedAt, "Very volatile.");
        PreTradeRiskContext context = BuildContext(regime: volatile_);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(RiskRejectionReason.ExcessiveVolatility);
    }

    [Fact]
    public void Evaluate_LowConfidenceVolatileRegime_Passes()
    {
        MarketRegimeClassification volatile_ = new(MarketRegime.Volatile, null, Percentage.FromPercent(10m), EvaluatedAt, "Mildly volatile.");
        PreTradeRiskContext context = BuildContext(regime: volatile_);

        PreTradeRiskEvaluation evaluation = PreTradeRiskEngine.Evaluate(context);

        RiskCheckOutcome volatility = evaluation.Outcomes.Single(o => o.Kind == PreTradeRiskCheckKind.Volatility);
        volatility.Passed.Should().BeTrue();
    }

    // ---- TradeIntent lifecycle integration / recovery ----

    [Fact]
    public void Evaluate_Rejection_DoesNotAllowSubsequentApproval()
    {
        PreTradeRiskContext context = BuildContext(botState: BotOperationalState.Halted);

        PreTradeRiskEngine.Evaluate(context);

        context.Intent.State.Should().Be(TradeIntentState.Rejected);
        Action attemptOverride = () => context.Intent.Approve(EvaluatedAt, "Manual override attempt.");
        attemptOverride.Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void Evaluate_SameIntentEvaluatedTwice_SecondCallFailsClosed()
    {
        PreTradeRiskContext context = BuildContext();

        PreTradeRiskEngine.Evaluate(context);
        Action secondEvaluation = () => PreTradeRiskEngine.Evaluate(context);

        secondEvaluation.Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void Evaluate_ApprovedIntent_HasAuditableTransitionHistory()
    {
        PreTradeRiskContext context = BuildContext();

        PreTradeRiskEngine.Evaluate(context);

        context.Intent.History.Should().HaveCount(2);
        context.Intent.History[0].ToState.Should().Be(TradeIntentState.PendingRiskEvaluation);
        context.Intent.History[1].ToState.Should().Be(TradeIntentState.Approved);
    }

    // ---- Concurrency ----

    [Fact]
    public void Evaluate_ManyIndependentIntentsConcurrently_AllApproveWithoutCorruption()
    {
        var contexts = Enumerable.Range(0, 50).Select(_ => BuildContext()).ToList();

        Parallel.ForEach(contexts, context => PreTradeRiskEngine.Evaluate(context));

        contexts.Should().OnlyContain(c => c.Intent.State == TradeIntentState.Approved);
    }
}
