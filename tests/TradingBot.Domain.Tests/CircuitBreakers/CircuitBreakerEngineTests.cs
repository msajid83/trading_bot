using TradingBot.Domain.CircuitBreakers;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.CircuitBreakers;

/// <summary>
/// Coverage for <see cref="CircuitBreakerEngine"/>. <see cref="At"/> anchors every test to a fixed
/// evaluation instant; each test supplies exactly the closed trades and parameters needed to
/// isolate the one check under test, mirroring the isolation approach used for
/// <c>PreTradeRiskEngineTests</c> and <c>PositionSizingEngineTests</c>.
/// </summary>
public sealed class CircuitBreakerEngineTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Symbol EthUsdt = Symbol.Create("ETHUSDT");

    private static Instant At(int hoursFromEpoch) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.Zero).AddHours(hoursFromEpoch));

    private static readonly Instant EvaluatedAt = At(100); // 2026-01-14, mid-day-ish offset

    private static ClosedTradeOutcome Trade(Symbol symbol, string strategy, decimal pnl, int hoursFromEpoch) =>
        ClosedTradeOutcome.Create(symbol, strategy, pnl, At(hoursFromEpoch));

    private static TradingPolicy ValidPolicy(decimal maxDailyLossPercent = 5m) => TradingPolicy.Create(
        SafetyCeilings.Default, OperatingMode.Simulation, liveTradingEnabled: false, futuresEnabled: false,
        Percentage.FromPercent(2m), Percentage.FromPercent(maxDailyLossPercent), maxOpenPositions: 10, maxOrderNotional: 50_000m,
        allowedSymbols: [BtcUsdt, EthUsdt]);

    private static CircuitBreakerContext BuildContext(
        IReadOnlyList<ClosedTradeOutcome>? trades = null,
        decimal currentEquity = 100_000m,
        decimal peakEquity = 100_000m,
        TradingPolicy? policy = null,
        CircuitBreakerParameters? parameters = null,
        IReadOnlyList<ActiveCooldown>? activeCooldowns = null,
        SafetyStateMachine? safetyMachine = null,
        Instant? evaluatedAtUtc = null) => new(
            trades ?? [],
            currentEquity,
            peakEquity,
            evaluatedAtUtc ?? EvaluatedAt,
            policy ?? ValidPolicy(),
            parameters ?? CircuitBreakerParameters.Create(),
            activeCooldowns,
            safetyMachine);

    // ---- Normal path ----

    [Fact]
    public void Evaluate_NoTradesNoLimitsConfigured_NothingFires()
    {
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext());

        evaluation.SystemHaltRequired.Should().BeFalse();
        evaluation.HaltedStrategies.Should().BeEmpty();
        evaluation.HaltedSymbols.Should().BeEmpty();
        evaluation.NewCooldowns.Should().BeEmpty();
        evaluation.Outcomes.Should().OnlyContain(o => !o.Triggered);
    }

    // ---- Per-trade loss ----

    [Fact]
    public void Evaluate_PerTradeLossExceedsLimit_FiresSystemLockout()
    {
        CircuitBreakerParameters parameters = CircuitBreakerParameters.Create(maxPerTradeLossPercent: Percentage.FromPercent(5m));
        List<ClosedTradeOutcome> trades = [Trade(BtcUsdt, "StratA", -6_000m, 99)];
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades, parameters: parameters));

        evaluation.SystemHaltRequired.Should().BeTrue();
        evaluation.Outcomes.Should().Contain(o => o.Kind == CircuitBreakerKind.PerTradeLoss && o.Triggered && o.Action == CircuitBreakerAction.Lockout);
    }

    [Fact]
    public void Evaluate_PerTradeLossWithinLimit_DoesNotFire()
    {
        CircuitBreakerParameters parameters = CircuitBreakerParameters.Create(maxPerTradeLossPercent: Percentage.FromPercent(5m));
        List<ClosedTradeOutcome> trades = [Trade(BtcUsdt, "StratA", -4_000m, 99)];
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades, parameters: parameters));

        evaluation.SystemHaltRequired.Should().BeFalse();
    }

    [Fact]
    public void Evaluate_PerTradeLossNotConfigured_DoesNotFireRegardlessOfLossSize()
    {
        List<ClosedTradeOutcome> trades = [Trade(BtcUsdt, "StratA", -50_000m, 99)];
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades));

        evaluation.Outcomes.Single(o => o.Kind == CircuitBreakerKind.PerTradeLoss).Triggered.Should().BeFalse();
    }

    [Fact]
    public void Evaluate_MostRecentTradeIsAWin_PerTradeCheckIgnoresEarlierBigLoss()
    {
        CircuitBreakerParameters parameters = CircuitBreakerParameters.Create(maxPerTradeLossPercent: Percentage.FromPercent(5m));
        List<ClosedTradeOutcome> trades = [Trade(BtcUsdt, "StratA", -20_000m, 90), Trade(BtcUsdt, "StratA", 100m, 99)];
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades, parameters: parameters));

        evaluation.Outcomes.Single(o => o.Kind == CircuitBreakerKind.PerTradeLoss).Triggered.Should().BeFalse();
    }

    // ---- Daily loss ----

    [Fact]
    public void Evaluate_DailyLossExceedsPolicyLimit_FiresSystemLockout()
    {
        // Policy default MaxDailyLossPercent = 5% of 100,000 = 5,000.
        List<ClosedTradeOutcome> trades = [Trade(BtcUsdt, "StratA", -3_000m, 99), Trade(EthUsdt, "StratB", -3_000m, 98)];
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades));

        evaluation.SystemHaltRequired.Should().BeTrue();
        evaluation.Outcomes.Should().Contain(o => o.Kind == CircuitBreakerKind.DailyLoss && o.Triggered);
    }

    [Fact]
    public void Evaluate_PriorDayLoss_ExcludedFromDailyCalculation()
    {
        // At(100) is 2026-01-14; a loss at hour 50 (2026-01-12) is a different UTC calendar day.
        List<ClosedTradeOutcome> trades = [Trade(BtcUsdt, "StratA", -50_000m, 50)];
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades));

        evaluation.Outcomes.Single(o => o.Kind == CircuitBreakerKind.DailyLoss).Triggered.Should().BeFalse();
    }

    // ---- Weekly loss ----

    [Fact]
    public void Evaluate_WeeklyLossExceedsLimit_FiresSystemLockout()
    {
        CircuitBreakerParameters parameters = CircuitBreakerParameters.Create(maxWeeklyLossPercent: Percentage.FromPercent(8m));
        List<ClosedTradeOutcome> trades = [Trade(BtcUsdt, "StratA", -4_500m, 20), Trade(EthUsdt, "StratB", -4_500m, 96)];
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades, parameters: parameters));

        evaluation.SystemHaltRequired.Should().BeTrue();
        evaluation.Outcomes.Should().Contain(o => o.Kind == CircuitBreakerKind.WeeklyLoss && o.Triggered);
    }

    [Fact]
    public void Evaluate_WeeklyLossNotConfigured_DoesNotFire()
    {
        List<ClosedTradeOutcome> trades = [Trade(BtcUsdt, "StratA", -50_000m, 20)];
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades));

        evaluation.Outcomes.Single(o => o.Kind == CircuitBreakerKind.WeeklyLoss).Triggered.Should().BeFalse();
    }

    [Fact]
    public void Evaluate_TradeOlderThanSevenDays_ExcludedFromWeeklyCalculation()
    {
        CircuitBreakerParameters parameters = CircuitBreakerParameters.Create(maxWeeklyLossPercent: Percentage.FromPercent(1m));
        // EvaluatedAt = At(100); 7 days = 168 hours earlier is At(-68). At(-70) is just outside the window.
        List<ClosedTradeOutcome> trades = [Trade(BtcUsdt, "StratA", -50_000m, -70)];
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades, parameters: parameters));

        evaluation.Outcomes.Single(o => o.Kind == CircuitBreakerKind.WeeklyLoss).Triggered.Should().BeFalse();
    }

    // ---- Rolling loss ----

    [Fact]
    public void Evaluate_RollingLossExceedsLimit_FiresCooldownAndProducesActiveCooldown()
    {
        CircuitBreakerParameters parameters = CircuitBreakerParameters.Create(
            maxRollingLossPercent: Percentage.FromPercent(3m), rollingWindow: TimeSpan.FromHours(4), rollingLossCooldown: TimeSpan.FromHours(2));
        List<ClosedTradeOutcome> trades = [Trade(BtcUsdt, "StratA", -4_000m, 99)];
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades, parameters: parameters));

        evaluation.SystemHaltRequired.Should().BeFalse();
        evaluation.Outcomes.Should().Contain(o => o.Kind == CircuitBreakerKind.RollingLoss && o.Triggered && o.Action == CircuitBreakerAction.Cooldown);
        evaluation.NewCooldowns.Should().ContainSingle(c => c.Kind == CircuitBreakerKind.RollingLoss);
        evaluation.NewCooldowns[0].ExpiresAtUtc.Value.Should().Be(EvaluatedAt.Value + TimeSpan.FromHours(2));
    }

    [Fact]
    public void Evaluate_TradeOutsideRollingWindow_Excluded()
    {
        CircuitBreakerParameters parameters = CircuitBreakerParameters.Create(
            maxRollingLossPercent: Percentage.FromPercent(1m), rollingWindow: TimeSpan.FromHours(4));
        List<ClosedTradeOutcome> trades = [Trade(BtcUsdt, "StratA", -50_000m, 90)]; // 10 hours before evaluation, outside a 4h window
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades, parameters: parameters));

        evaluation.Outcomes.Single(o => o.Kind == CircuitBreakerKind.RollingLoss).Triggered.Should().BeFalse();
    }

    // ---- Drawdown ----

    [Fact]
    public void Evaluate_DrawdownExceedsLimit_FiresSystemLockout()
    {
        CircuitBreakerParameters parameters = CircuitBreakerParameters.Create(maxDrawdownPercent: Percentage.FromPercent(10m));
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(
            BuildContext(currentEquity: 88_000m, peakEquity: 100_000m, parameters: parameters));

        evaluation.SystemHaltRequired.Should().BeTrue();
        evaluation.Outcomes.Should().Contain(o => o.Kind == CircuitBreakerKind.Drawdown && o.Triggered);
    }

    [Fact]
    public void Evaluate_NoPeakEquityRecorded_DoesNotFire()
    {
        CircuitBreakerParameters parameters = CircuitBreakerParameters.Create(maxDrawdownPercent: Percentage.FromPercent(1m));
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(
            BuildContext(currentEquity: 50_000m, peakEquity: 0m, parameters: parameters));

        evaluation.Outcomes.Single(o => o.Kind == CircuitBreakerKind.Drawdown).Triggered.Should().BeFalse();
    }

    [Fact]
    public void Evaluate_DrawdownNotConfigured_DoesNotFire()
    {
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(currentEquity: 1_000m, peakEquity: 100_000m));

        evaluation.Outcomes.Single(o => o.Kind == CircuitBreakerKind.Drawdown).Triggered.Should().BeFalse();
    }

    // ---- Consecutive loss ----

    [Fact]
    public void Evaluate_ConsecutiveLossesReachLimit_FiresCooldown()
    {
        CircuitBreakerParameters parameters = CircuitBreakerParameters.Create(maxConsecutiveLosses: 3, consecutiveLossCooldown: TimeSpan.FromMinutes(45));
        List<ClosedTradeOutcome> trades =
        [
            Trade(BtcUsdt, "StratA", -100m, 97),
            Trade(BtcUsdt, "StratA", -100m, 98),
            Trade(BtcUsdt, "StratA", -100m, 99),
        ];
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades, parameters: parameters));

        evaluation.Outcomes.Should().Contain(o => o.Kind == CircuitBreakerKind.ConsecutiveLoss && o.Triggered && o.Action == CircuitBreakerAction.Cooldown);
        evaluation.NewCooldowns.Should().ContainSingle(c => c.Kind == CircuitBreakerKind.ConsecutiveLoss);
    }

    [Fact]
    public void Evaluate_ConsecutiveLossesBrokenByAWin_DoesNotFire()
    {
        CircuitBreakerParameters parameters = CircuitBreakerParameters.Create(maxConsecutiveLosses: 3);
        List<ClosedTradeOutcome> trades =
        [
            Trade(BtcUsdt, "StratA", -100m, 95),
            Trade(BtcUsdt, "StratA", -100m, 96),
            Trade(BtcUsdt, "StratA", 50m, 97), // breaks the streak, counting backward from the most recent trade
            Trade(BtcUsdt, "StratA", -100m, 98),
            Trade(BtcUsdt, "StratA", -100m, 99),
        ];
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades, parameters: parameters));

        evaluation.Outcomes.Single(o => o.Kind == CircuitBreakerKind.ConsecutiveLoss).Triggered.Should().BeFalse();
    }

    [Fact]
    public void Evaluate_ConsecutiveLossLimitNotConfigured_DoesNotFire()
    {
        List<ClosedTradeOutcome> trades = Enumerable.Range(0, 10).Select(i => Trade(BtcUsdt, "StratA", -1m, 90 + i)).ToList();
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades));

        evaluation.Outcomes.Single(o => o.Kind == CircuitBreakerKind.ConsecutiveLoss).Triggered.Should().BeFalse();
    }

    // ---- Strategy loss (scoped) ----

    [Fact]
    public void Evaluate_StrategyLossExceedsLimit_HaltsOnlyThatStrategy_NotTheSystem()
    {
        CircuitBreakerParameters parameters = CircuitBreakerParameters.Create(maxStrategyLossPercent: Percentage.FromPercent(4m));
        // StratB's win keeps the combined daily P&L (-5,000 + 2,000 = -3,000, 3%) safely under the
        // default 5% daily policy limit, isolating this test to the strategy-loss check alone.
        List<ClosedTradeOutcome> trades =
        [
            Trade(BtcUsdt, "StratA", -5_000m, 99),
            Trade(EthUsdt, "StratB", 2_000m, 99),
        ];
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades, parameters: parameters));

        evaluation.SystemHaltRequired.Should().BeFalse();
        evaluation.HaltedStrategies.Should().ContainSingle().Which.Should().Be("StratA");
    }

    [Fact]
    public void Evaluate_StrategyLossNotConfigured_DoesNotFire()
    {
        List<ClosedTradeOutcome> trades = [Trade(BtcUsdt, "StratA", -50_000m, 99)];
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades));

        evaluation.HaltedStrategies.Should().BeEmpty();
    }

    // ---- Symbol loss (scoped) ----

    [Fact]
    public void Evaluate_SymbolLossExceedsLimit_HaltsOnlyThatSymbol()
    {
        CircuitBreakerParameters parameters = CircuitBreakerParameters.Create(maxSymbolLossPercent: Percentage.FromPercent(4m));
        // See the strategy-loss test above for why the second trade is a win, not a smaller loss.
        List<ClosedTradeOutcome> trades =
        [
            Trade(BtcUsdt, "StratA", -5_000m, 99),
            Trade(EthUsdt, "StratB", 2_000m, 99),
        ];
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades, parameters: parameters));

        evaluation.SystemHaltRequired.Should().BeFalse();
        evaluation.HaltedSymbols.Should().ContainSingle().Which.Should().Be("BTCUSDT");
    }

    [Fact]
    public void Evaluate_SymbolLossNotConfigured_DoesNotFire()
    {
        List<ClosedTradeOutcome> trades = [Trade(BtcUsdt, "StratA", -50_000m, 99)];
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades));

        evaluation.HaltedSymbols.Should().BeEmpty();
    }

    // ---- SafetyStateMachine integration ----

    [Fact]
    public void Evaluate_LockoutTriggerWithSafetyMachine_HaltsTheMachine()
    {
        SafetyStateMachine machine = SafetyStateMachine.CreateNormal(At(0));
        CircuitBreakerParameters parameters = CircuitBreakerParameters.Create(maxPerTradeLossPercent: Percentage.FromPercent(5m));
        List<ClosedTradeOutcome> trades = [Trade(BtcUsdt, "StratA", -6_000m, 99)];

        CircuitBreakerEngine.Evaluate(BuildContext(trades: trades, parameters: parameters, safetyMachine: machine));

        machine.State.Should().Be(SafetyState.Halted);
    }

    [Fact]
    public void Evaluate_CooldownTriggerWithSafetyMachine_DegradesTheMachine()
    {
        SafetyStateMachine machine = SafetyStateMachine.CreateNormal(At(0));
        CircuitBreakerParameters parameters = CircuitBreakerParameters.Create(maxConsecutiveLosses: 2);
        List<ClosedTradeOutcome> trades = [Trade(BtcUsdt, "StratA", -1m, 98), Trade(BtcUsdt, "StratA", -1m, 99)];

        CircuitBreakerEngine.Evaluate(BuildContext(trades: trades, parameters: parameters, safetyMachine: machine));

        machine.State.Should().Be(SafetyState.Degraded);
    }

    [Fact]
    public void Evaluate_SafetyMachineAlreadyHalted_DoesNotThrowAndStaysHalted()
    {
        SafetyStateMachine machine = SafetyStateMachine.CreateNormal(At(0));
        machine.Halt(SafetyTrigger.ManualEmergencyStop, At(1));

        CircuitBreakerParameters parameters = CircuitBreakerParameters.Create(maxPerTradeLossPercent: Percentage.FromPercent(5m));
        List<ClosedTradeOutcome> trades = [Trade(BtcUsdt, "StratA", -6_000m, 99)];

        Action act = () => CircuitBreakerEngine.Evaluate(BuildContext(trades: trades, parameters: parameters, safetyMachine: machine));

        act.Should().NotThrow();
        machine.State.Should().Be(SafetyState.Halted);
    }

    [Fact]
    public void Evaluate_LockoutAndCooldownBothFire_MachineGoesStraightToHalted()
    {
        SafetyStateMachine machine = SafetyStateMachine.CreateNormal(At(0));
        CircuitBreakerParameters parameters = CircuitBreakerParameters.Create(
            maxPerTradeLossPercent: Percentage.FromPercent(5m), maxConsecutiveLosses: 2);
        List<ClosedTradeOutcome> trades = [Trade(BtcUsdt, "StratA", -6_000m, 98), Trade(BtcUsdt, "StratA", -6_000m, 99)];

        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades, parameters: parameters, safetyMachine: machine));

        evaluation.SystemHaltRequired.Should().BeTrue();
        machine.State.Should().Be(SafetyState.Halted);
    }

    // ---- Recovery ----

    [Fact]
    public void Evaluate_PreviousCooldownExpired_NoLongerReportedAsHalted()
    {
        ActiveCooldown expired = new(
            CircuitBreakerKind.StrategyLoss, CircuitBreakerScope.Strategy, "StratA", At(50), At(90), "Previously cooling down.");
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(activeCooldowns: [expired]));

        evaluation.HaltedStrategies.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_PreviousCooldownStillActive_StillReportedAsHalted()
    {
        ActiveCooldown stillActive = new(
            CircuitBreakerKind.StrategyLoss, CircuitBreakerScope.Strategy, "StratA", At(90), At(150), "Still cooling down.");
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(BuildContext(activeCooldowns: [stillActive]));

        evaluation.HaltedStrategies.Should().ContainSingle().Which.Should().Be("StratA");
    }

    // ---- Concurrency ----

    [Fact]
    public void Evaluate_ManyIndependentContextsConcurrently_AllProduceConsistentResults()
    {
        CircuitBreakerParameters parameters = CircuitBreakerParameters.Create(maxPerTradeLossPercent: Percentage.FromPercent(5m));
        List<ClosedTradeOutcome> trades = [Trade(BtcUsdt, "StratA", -6_000m, 99)];
        var machines = Enumerable.Range(0, 50).Select(_ => SafetyStateMachine.CreateNormal(At(0))).ToList();
        var results = new CircuitBreakerEvaluation[machines.Count];

        Parallel.For(0, machines.Count, i =>
            results[i] = CircuitBreakerEngine.Evaluate(BuildContext(trades: trades, parameters: parameters, safetyMachine: machines[i])));

        results.Should().OnlyContain(r => r.SystemHaltRequired);
        machines.Should().OnlyContain(m => m.State == SafetyState.Halted);
    }
}
