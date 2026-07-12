using TradingBot.Domain.Backtesting;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;
using TradingBot.Domain.Validation;

namespace TradingBot.Domain.Tests.Validation;

/// <summary>Coverage for <see cref="PromotionGate"/> and <see cref="PromotionCriteria"/>.</summary>
public sealed class PromotionGateTests
{
    private static Instant At(int minute) => Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(minute));

    private static BacktestResult Result(decimal initialEquity, decimal finalEquity, IReadOnlyList<EquityCurvePoint> curve) =>
        BacktestResult.Create([], curve, initialEquity, finalEquity, totalFees: 0m);

    private static WalkForwardFold ProfitableFold(int index) => new(
        index, At(index * 10), At(index * 10 + 1), Result(1000m, 1100m, [new EquityCurvePoint(At(index * 10), 1000m), new EquityCurvePoint(At(index * 10 + 1), 1100m)]));

    private static WalkForwardFold LosingFold(int index) => new(
        index, At(index * 10), At(index * 10 + 1), Result(1000m, 900m, [new EquityCurvePoint(At(index * 10), 1000m), new EquityCurvePoint(At(index * 10 + 1), 900m)]));

    // ---- Normal: all criteria satisfied ----

    [Fact]
    public void Evaluate_AllCriteriaSatisfied_Passes()
    {
        var result = new WalkForwardResult([ProfitableFold(0), ProfitableFold(1), ProfitableFold(2)]);
        PromotionCriteria criteria = PromotionCriteria.Create(
            minFolds: 3, minStabilityScore: Percentage.FromPercent(80m), maxWorstDrawdown: Percentage.FromPercent(50m));

        PromotionGateResult gateResult = PromotionGate.Evaluate(result, criteria);

        gateResult.Passed.Should().BeTrue();
        gateResult.Reasons.Should().BeEmpty();
    }

    // ---- Normal: multiple criteria fail simultaneously and are all reported ----

    [Fact]
    public void Evaluate_MultipleCriteriaFail_ReportsEveryFailure()
    {
        var result = new WalkForwardResult([ProfitableFold(0), LosingFold(1), LosingFold(2)]);
        PromotionCriteria criteria = PromotionCriteria.Create(
            minFolds: 5, minStabilityScore: Percentage.FromPercent(90m), maxWorstDrawdown: Percentage.FromPercent(5m));

        PromotionGateResult gateResult = PromotionGate.Evaluate(result, criteria);

        gateResult.Passed.Should().BeFalse();
        gateResult.Reasons.Should().HaveCount(3, "MinFolds, MinStabilityScore, and MaxWorstDrawdown must all fail");
    }

    // ---- Boundary: no criteria configured always passes ----

    [Fact]
    public void Evaluate_NoCriteriaConfigured_AlwaysPasses()
    {
        var result = new WalkForwardResult([LosingFold(0)]);

        PromotionGateResult gateResult = PromotionGate.Evaluate(result, PromotionCriteria.Create());

        gateResult.Passed.Should().BeTrue();
    }

    // ---- Boundary: exact threshold equality passes (inclusive bounds) ----

    [Fact]
    public void Evaluate_ExactThresholdMatch_Passes()
    {
        var result = new WalkForwardResult([ProfitableFold(0), LosingFold(1)]); // stability = 0.5

        PromotionGateResult gateResult = PromotionGate.Evaluate(result, PromotionCriteria.Create(minStabilityScore: Percentage.FromPercent(50m)));

        gateResult.Passed.Should().BeTrue();
    }

    // ---- Failure ----

    [Fact]
    public void Evaluate_NullResult_Throws()
    {
        Action act = () => PromotionGate.Evaluate(null!, PromotionCriteria.Create());

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Evaluate_NullCriteria_Throws()
    {
        Action act = () => PromotionGate.Evaluate(new WalkForwardResult([]), null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void PromotionCriteria_Create_NonPositiveMinFolds_Throws()
    {
        Action act = () => PromotionCriteria.Create(minFolds: 0);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ---- Concurrency ----

    [Fact]
    public void Evaluate_ManyParallelCalls_AllProduceEquivalentResults()
    {
        var result = new WalkForwardResult([ProfitableFold(0), LosingFold(1), ProfitableFold(2)]);
        PromotionCriteria criteria = PromotionCriteria.Create(minFolds: 3, minStabilityScore: Percentage.FromPercent(60m));
        var results = new PromotionGateResult[20];

        Parallel.For(0, 20, i => results[i] = PromotionGate.Evaluate(result, criteria));

        results.Should().AllSatisfy(r => r.Should().BeEquivalentTo(results[0]));
    }
}
