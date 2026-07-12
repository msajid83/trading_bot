using TradingBot.Domain.Exchange;
using TradingBot.Domain.PositionManagement;
using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.PositionManagement;

/// <summary>
/// Coverage for <see cref="ProtectiveExitTracker"/>: stops, targets, trailing (never moves
/// unfavorably), break-even, partial exits with dust handling, time stops, and single-owner
/// exit claiming under concurrency.
/// </summary>
public sealed class ProtectiveExitTrackerTests
{
    private static Instant At(int minute) => Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(minute));

    private static ProtectiveExitTracker LongTracker(ProtectiveExitPlan plan, decimal entry = 100m) =>
        ProtectiveExitTracker.Create(PositionId.NewId(), PositionSide.Long, Price.Create(entry), plan, At(0));

    private static ProtectiveExitTracker ShortTracker(ProtectiveExitPlan plan, decimal entry = 100m) =>
        ProtectiveExitTracker.Create(PositionId.NewId(), PositionSide.Short, Price.Create(entry), plan, At(0));

    private static readonly Quantity DefaultQuantity = Quantity.Create(10m);

    // ---- Normal path ----

    [Fact]
    public void Evaluate_PriceBetweenStopAndTargets_NoAction()
    {
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(initialStopLossPrice: Price.Create(90m)));

        ExitDecision decision = tracker.Evaluate(Price.Create(105m), DefaultQuantity, null, At(1));

        decision.Action.Should().Be(ExitActionKind.None);
    }

    [Fact]
    public void Evaluate_LongStopBreached_ReturnsFullExitStopLoss()
    {
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(initialStopLossPrice: Price.Create(90m)));

        ExitDecision decision = tracker.Evaluate(Price.Create(89m), DefaultQuantity, null, At(1));

        decision.Action.Should().Be(ExitActionKind.StopLoss);
        decision.ExitFraction.Value.Should().Be(1m);
    }

    [Fact]
    public void Evaluate_ShortStopBreached_ReturnsFullExitStopLoss()
    {
        ProtectiveExitTracker tracker = ShortTracker(ProtectiveExitPlan.Create(initialStopLossPrice: Price.Create(110m)));

        ExitDecision decision = tracker.Evaluate(Price.Create(111m), DefaultQuantity, null, At(1));

        decision.Action.Should().Be(ExitActionKind.StopLoss);
    }

    [Fact]
    public void Evaluate_TakeProfitLevelReached_ReturnsPartialExit()
    {
        ExitLevel tp1 = ExitLevel.Create(Price.Create(110m), Percentage.FromPercent(50m), "TP1");
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(takeProfitLevels: [tp1]));

        ExitDecision decision = tracker.Evaluate(Price.Create(110m), DefaultQuantity, null, At(1));

        decision.Action.Should().Be(ExitActionKind.TakeProfit);
        decision.ExitFraction.Value.Should().Be(0.5m);
    }

    [Fact]
    public void Evaluate_MultipleLevels_EachFiresOnceInOrder()
    {
        ExitLevel tp1 = ExitLevel.Create(Price.Create(105m), Percentage.FromPercent(50m), "TP1");
        ExitLevel tp2 = ExitLevel.Create(Price.Create(110m), Percentage.FromPercent(100m), "TP2");
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(takeProfitLevels: [tp1, tp2]));

        ExitDecision first = tracker.Evaluate(Price.Create(106m), DefaultQuantity, null, At(1));
        ExitDecision second = tracker.Evaluate(Price.Create(106m), DefaultQuantity, null, At(2));
        ExitDecision third = tracker.Evaluate(Price.Create(111m), DefaultQuantity, null, At(3));

        first.Action.Should().Be(ExitActionKind.TakeProfit);
        first.TriggerPrice!.Value.Value.Should().Be(105m);
        second.Action.Should().Be(ExitActionKind.None, "TP1 already fired and must not re-trigger");
        third.Action.Should().Be(ExitActionKind.TakeProfit);
        third.TriggerPrice!.Value.Value.Should().Be(110m);
    }

    // ---- Boundary ----

    [Fact]
    public void Evaluate_PriceExactlyAtStop_Triggers()
    {
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(initialStopLossPrice: Price.Create(90m)));

        ExitDecision decision = tracker.Evaluate(Price.Create(90m), DefaultQuantity, null, At(1));

        decision.Action.Should().Be(ExitActionKind.StopLoss);
    }

    [Fact]
    public void Evaluate_PriceExactlyAtTakeProfitLevel_Triggers()
    {
        ExitLevel tp1 = ExitLevel.Create(Price.Create(110m), Percentage.FromPercent(50m), "TP1");
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(takeProfitLevels: [tp1]));

        ExitDecision decision = tracker.Evaluate(Price.Create(110m), DefaultQuantity, null, At(1));

        decision.Action.Should().Be(ExitActionKind.TakeProfit);
    }

    // ---- Trailing stop ----

    [Fact]
    public void Evaluate_TrailingStop_NeverMovesBackward()
    {
        TrailingStopConfig trailing = TrailingStopConfig.Create(Percentage.FromPercent(2m), Percentage.FromPercent(5m));
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(initialStopLossPrice: Price.Create(90m), trailing: trailing));

        tracker.Evaluate(Price.Create(120m), DefaultQuantity, null, At(1)); // activates trailing: stop -> 120*0.95=114
        Price? afterPeak = tracker.CurrentStopPrice;

        tracker.Evaluate(Price.Create(115m), DefaultQuantity, null, At(2)); // price dips, but not below stop
        Price? afterDip = tracker.CurrentStopPrice;

        afterPeak!.Value.Value.Should().Be(114m);
        afterDip.Should().Be(afterPeak, "a dip that doesn't breach the stop must never loosen it");
    }

    [Fact]
    public void Evaluate_TrailingNotYetActivated_StopStaysAtOriginal()
    {
        TrailingStopConfig trailing = TrailingStopConfig.Create(Percentage.FromPercent(10m), Percentage.FromPercent(5m));
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(initialStopLossPrice: Price.Create(90m), trailing: trailing));

        tracker.Evaluate(Price.Create(105m), DefaultQuantity, null, At(1)); // +5%, below 10% activation

        tracker.CurrentStopPrice!.Value.Value.Should().Be(90m);
    }

    [Fact]
    public void Evaluate_TrailingActivatedAndBreached_ReturnsTrailingStopAction()
    {
        TrailingStopConfig trailing = TrailingStopConfig.Create(Percentage.FromPercent(2m), Percentage.FromPercent(5m));
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(initialStopLossPrice: Price.Create(90m), trailing: trailing));

        tracker.Evaluate(Price.Create(120m), DefaultQuantity, null, At(1)); // stop -> 114
        ExitDecision decision = tracker.Evaluate(Price.Create(113m), DefaultQuantity, null, At(2));

        decision.Action.Should().Be(ExitActionKind.TrailingStop);
    }

    // ---- Break-even ----

    [Fact]
    public void Evaluate_BreakEvenActivated_MovesStopToEntryPlusOffset()
    {
        BreakEvenConfig breakEven = BreakEvenConfig.Create(Percentage.FromPercent(3m), Percentage.FromPercent(0.1m));
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(initialStopLossPrice: Price.Create(90m), breakEven: breakEven));

        tracker.Evaluate(Price.Create(104m), DefaultQuantity, null, At(1)); // +4% >= 3% activation

        tracker.CurrentStopPrice!.Value.Value.Should().Be(100.1m);
    }

    [Fact]
    public void Evaluate_BreakEvenTriggersOnlyOnce_SubsequentRetraceDoesNotReset()
    {
        BreakEvenConfig breakEven = BreakEvenConfig.Create(Percentage.FromPercent(3m), Percentage.FromPercent(0m));
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(initialStopLossPrice: Price.Create(90m), breakEven: breakEven));

        tracker.Evaluate(Price.Create(104m), DefaultQuantity, null, At(1)); // triggers break-even -> stop 100
        tracker.Evaluate(Price.Create(101m), DefaultQuantity, null, At(2)); // retrace, still above stop

        tracker.CurrentStopPrice!.Value.Value.Should().Be(100m);
    }

    [Fact]
    public void Evaluate_BreakEvenStopBreach_LabelsActionAsBreakEven()
    {
        BreakEvenConfig breakEven = BreakEvenConfig.Create(Percentage.FromPercent(3m), Percentage.FromPercent(0m));
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(initialStopLossPrice: Price.Create(90m), breakEven: breakEven));

        tracker.Evaluate(Price.Create(104m), DefaultQuantity, null, At(1));
        ExitDecision decision = tracker.Evaluate(Price.Create(100m), DefaultQuantity, null, At(2));

        decision.Action.Should().Be(ExitActionKind.BreakEven);
    }

    // ---- Time stop ----

    [Fact]
    public void Evaluate_TimeStopElapsed_ReturnsFullExit()
    {
        TimeStopConfig timeStop = TimeStopConfig.Create(TimeSpan.FromMinutes(30));
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(timeStop: timeStop));

        ExitDecision decision = tracker.Evaluate(Price.Create(100m), DefaultQuantity, null, At(30));

        decision.Action.Should().Be(ExitActionKind.TimeStop);
        decision.ExitFraction.Value.Should().Be(1m);
    }

    [Fact]
    public void Evaluate_TimeStopNotYetElapsed_NoAction()
    {
        TimeStopConfig timeStop = TimeStopConfig.Create(TimeSpan.FromMinutes(30));
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(timeStop: timeStop));

        ExitDecision decision = tracker.Evaluate(Price.Create(100m), DefaultQuantity, null, At(29));

        decision.Action.Should().Be(ExitActionKind.None);
    }

    [Fact]
    public void Evaluate_StopBreachTakesPriorityOverTimeStop()
    {
        TimeStopConfig timeStop = TimeStopConfig.Create(TimeSpan.FromMinutes(30));
        ProtectiveExitTracker tracker = LongTracker(
            ProtectiveExitPlan.Create(initialStopLossPrice: Price.Create(90m), timeStop: timeStop));

        ExitDecision decision = tracker.Evaluate(Price.Create(89m), DefaultQuantity, null, At(30));

        decision.Action.Should().Be(ExitActionKind.StopLoss);
    }

    // ---- Dust handling ----

    [Fact]
    public void Evaluate_PartialExitWouldLeaveDust_BumpsToFullExit()
    {
        LotSizeFilter filter = LotSizeFilter.Create(1m, 0m, 0m);
        ExitLevel tp1 = ExitLevel.Create(Price.Create(110m), Percentage.FromPercent(90m), "TP1");
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(takeProfitLevels: [tp1]));

        // 90% of 9.5 = 8.55 exits, leaving 0.95 remaining -- below the exchange's MinQty of 1.
        ExitDecision decision = tracker.Evaluate(Price.Create(110m), Quantity.Create(9.5m), filter, At(1));

        decision.DustAdjusted.Should().BeTrue();
        decision.ExitFraction.Value.Should().Be(1m);
    }

    [Fact]
    public void Evaluate_PartialExitLeavesSufficientRemainder_StaysPartial()
    {
        LotSizeFilter filter = LotSizeFilter.Create(1m, 0m, 0m);
        ExitLevel tp1 = ExitLevel.Create(Price.Create(110m), Percentage.FromPercent(50m), "TP1");
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(takeProfitLevels: [tp1]));

        ExitDecision decision = tracker.Evaluate(Price.Create(110m), Quantity.Create(10m), filter, At(1));

        decision.DustAdjusted.Should().BeFalse();
        decision.ExitFraction.Value.Should().Be(0.5m);
    }

    [Fact]
    public void Evaluate_NoLotSizeFilterSupplied_SkipsDustCheck()
    {
        ExitLevel tp1 = ExitLevel.Create(Price.Create(110m), Percentage.FromPercent(90m), "TP1");
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(takeProfitLevels: [tp1]));

        ExitDecision decision = tracker.Evaluate(Price.Create(110m), Quantity.Create(10.5m), null, At(1));

        decision.DustAdjusted.Should().BeFalse();
        decision.ExitFraction.Value.Should().Be(0.9m);
    }

    // ---- Single-owner exit claim ----

    [Fact]
    public void TryClaimExit_SecondCaller_FailsUntilReleased()
    {
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(initialStopLossPrice: Price.Create(90m)));

        bool first = tracker.TryClaimExit();
        bool second = tracker.TryClaimExit();
        tracker.ReleaseExit();
        bool third = tracker.TryClaimExit();

        first.Should().BeTrue();
        second.Should().BeFalse();
        third.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhileExitClaimed_ReturnsNoActionRegardlessOfPrice()
    {
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(initialStopLossPrice: Price.Create(90m)));
        tracker.TryClaimExit();

        ExitDecision decision = tracker.Evaluate(Price.Create(10m), DefaultQuantity, null, At(1));

        decision.Action.Should().Be(ExitActionKind.None);
    }

    // ---- Recovery ----

    [Fact]
    public void ReleaseExit_AllowsSubsequentEvaluateToResumeNormally()
    {
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(initialStopLossPrice: Price.Create(90m)));
        tracker.TryClaimExit();
        tracker.Evaluate(Price.Create(80m), DefaultQuantity, null, At(1)).Action.Should().Be(ExitActionKind.None);

        tracker.ReleaseExit();
        ExitDecision decision = tracker.Evaluate(Price.Create(80m), DefaultQuantity, null, At(2));

        decision.Action.Should().Be(ExitActionKind.StopLoss);
    }

    // ---- Concurrency ----

    [Fact]
    public void TryClaimExit_ConcurrentClaims_OnlyOneSucceeds()
    {
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(initialStopLossPrice: Price.Create(90m)));
        var results = new bool[50];

        Parallel.For(0, 50, i => results[i] = tracker.TryClaimExit());

        results.Count(r => r).Should().Be(1);
    }

    [Fact]
    public void Evaluate_ConcurrentCallsWithRisingPrices_ExtremeTrackedWithoutCorruption()
    {
        TrailingStopConfig trailing = TrailingStopConfig.Create(Percentage.FromPercent(1m), Percentage.FromPercent(5m));
        ProtectiveExitTracker tracker = LongTracker(ProtectiveExitPlan.Create(initialStopLossPrice: Price.Create(90m), trailing: trailing));
        decimal[] prices = [.. Enumerable.Range(101, 50).Select(p => (decimal)p)];

        Parallel.ForEach(prices, price => tracker.Evaluate(Price.Create(price), DefaultQuantity, null, At(1)));

        // Highest price reached is 150 -> trailing stop should be 150 * 0.95 = 142.5, regardless of thread interleaving.
        tracker.CurrentStopPrice!.Value.Value.Should().Be(142.5m);
    }
}
