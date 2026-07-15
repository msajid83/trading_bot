using TradingBot.Domain.Futures;
using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Futures;

public sealed class FuturesTradingGateEvaluatorTests
{
    private static readonly Instant Now = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    private static FuturesPosition IsolatedPosition(decimal amt = 0.5m) =>
        FuturesPosition.Create(BtcUsdt, null, MarginType.Isolated, 10, 50_000m, amt, 0m, 2_500m, Now);

    private static FuturesPosition CrossPosition(decimal amt = 0.5m) =>
        FuturesPosition.Create(BtcUsdt, null, MarginType.Cross, 10, 50_000m, amt, 0m, 0m, Now);

    // ---- Normal ----

    [Fact]
    public void Evaluate_AllConditionsSatisfied_Allows()
    {
        FuturesTradingGateResult result = FuturesTradingGateEvaluator.Evaluate(
            futuresTradingPermitted: true, currentPositionMode: PositionMode.OneWay, [IsolatedPosition()]);

        result.Allowed.Should().BeTrue();
        result.Reasons.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_FuturesNotPermitted_Denies()
    {
        FuturesTradingGateResult result = FuturesTradingGateEvaluator.Evaluate(
            futuresTradingPermitted: false, currentPositionMode: PositionMode.OneWay, [IsolatedPosition()]);

        result.Allowed.Should().BeFalse();
        result.Reasons.Should().ContainSingle(r => r.Contains("not permitted"));
    }

    [Fact]
    public void Evaluate_HedgePositionMode_Denies()
    {
        FuturesTradingGateResult result = FuturesTradingGateEvaluator.Evaluate(
            futuresTradingPermitted: true, currentPositionMode: PositionMode.Hedge, [IsolatedPosition()]);

        result.Allowed.Should().BeFalse();
        result.Reasons.Should().ContainSingle(r => r.Contains("Position mode"));
    }

    [Fact]
    public void Evaluate_CrossMarginOpenPosition_Denies()
    {
        FuturesTradingGateResult result = FuturesTradingGateEvaluator.Evaluate(
            futuresTradingPermitted: true, currentPositionMode: PositionMode.OneWay, [CrossPosition()]);

        result.Allowed.Should().BeFalse();
        result.Reasons.Should().ContainSingle(r => r.Contains("Cross"));
    }

    [Fact]
    public void Evaluate_MultipleFailures_ReportsEveryFailure()
    {
        FuturesTradingGateResult result = FuturesTradingGateEvaluator.Evaluate(
            futuresTradingPermitted: false, currentPositionMode: PositionMode.Hedge, [CrossPosition()]);

        result.Allowed.Should().BeFalse();
        result.Reasons.Should().HaveCount(3);
    }

    // ---- Boundary ----

    [Fact]
    public void Evaluate_FlatCrossMarginPosition_DoesNotDeny()
    {
        FuturesTradingGateResult result = FuturesTradingGateEvaluator.Evaluate(
            futuresTradingPermitted: true, currentPositionMode: PositionMode.OneWay, [CrossPosition(amt: 0m)]);

        result.Allowed.Should().BeTrue("a flat position carries no risk regardless of its recorded margin type");
    }

    [Fact]
    public void Evaluate_NoOpenPositions_Allows()
    {
        FuturesTradingGateResult result = FuturesTradingGateEvaluator.Evaluate(
            futuresTradingPermitted: true, currentPositionMode: PositionMode.OneWay, []);

        result.Allowed.Should().BeTrue();
    }

    // ---- Failure ----

    [Fact]
    public void Evaluate_NullPositions_Throws()
    {
        Action act = () => FuturesTradingGateEvaluator.Evaluate(true, PositionMode.OneWay, null!);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- Concurrency ----

    [Fact]
    public void Evaluate_ManyParallelCalls_AllProduceEquivalentResults()
    {
        var results = new FuturesTradingGateResult[20];

        Parallel.For(0, 20, i => results[i] = FuturesTradingGateEvaluator.Evaluate(
            futuresTradingPermitted: true, currentPositionMode: PositionMode.OneWay, [IsolatedPosition(), CrossPosition(amt: 0m)]));

        results.Should().AllSatisfy(r => r.Should().BeEquivalentTo(results[0]));
    }
}
