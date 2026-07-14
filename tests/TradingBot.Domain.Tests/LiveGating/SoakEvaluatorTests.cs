using TradingBot.Domain.Backtesting;
using TradingBot.Domain.LiveGating;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Reporting;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.LiveGating;

public sealed class SoakEvaluatorTests
{
    private static readonly Instant Start = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private static readonly Instant End = Instant.FromUtc(new DateTimeOffset(2026, 1, 8, 0, 0, 0, TimeSpan.Zero));

    private static PerformanceReport ReportWith(int totalTrades, decimal maxDrawdownFraction)
    {
        // Build a report with a controlled trade count and drawdown by constructing an equity
        // curve directly, mirroring PerformanceReportBuilderTests' own approach.
        List<EquityCurvePoint> curve =
        [
            new(Start, 10_000m),
            new(Start, 10_000m * (1 - maxDrawdownFraction)),
            new(End, 10_000m),
        ];
        List<BacktestTrade> trades = [.. Enumerable.Range(0, totalTrades).Select(i => new BacktestTrade(
            Start, TradeSide.Sell, Price.Create(100m), Quantity.Create(1m), 0m, i % 2 == 0 ? 10m : -5m, ExitReason.TakeProfit))];

        return PerformanceReportBuilder.Build(trades, curve, 10_000m, 10_000m, Start, End);
    }

    // ---- Normal ----

    [Fact]
    public void Evaluate_AllCriteriaSatisfied_Passes()
    {
        PerformanceReport report = ReportWith(totalTrades: 50, maxDrawdownFraction: 0.05m);
        SoakCriteria criteria = SoakCriteria.Create(minDuration: TimeSpan.FromDays(5), minTradeCount: 30, maxDrawdown: Percentage.FromPercent(10m));

        SoakResult result = SoakEvaluator.Evaluate(TimeSpan.FromDays(7), report, criteria);

        result.Passed.Should().BeTrue();
        result.Reasons.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_MultipleCriteriaFail_ReportsEveryFailure()
    {
        PerformanceReport report = ReportWith(totalTrades: 5, maxDrawdownFraction: 0.5m);
        SoakCriteria criteria = SoakCriteria.Create(minDuration: TimeSpan.FromDays(7), minTradeCount: 30, maxDrawdown: Percentage.FromPercent(10m));

        SoakResult result = SoakEvaluator.Evaluate(TimeSpan.FromDays(1), report, criteria);

        result.Passed.Should().BeFalse();
        result.Reasons.Should().HaveCount(3, "duration, trade count, and drawdown must all fail");
    }

    // ---- Boundary ----

    [Fact]
    public void Evaluate_NoCriteriaConfigured_AlwaysPasses()
    {
        PerformanceReport report = ReportWith(totalTrades: 0, maxDrawdownFraction: 1m);

        SoakResult result = SoakEvaluator.Evaluate(TimeSpan.Zero, report, SoakCriteria.Create());

        result.Passed.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_ElapsedDurationExactlyAtMinimum_Passes()
    {
        PerformanceReport report = ReportWith(totalTrades: 0, maxDrawdownFraction: 0m);
        SoakCriteria criteria = SoakCriteria.Create(minDuration: TimeSpan.FromDays(7));

        SoakResult result = SoakEvaluator.Evaluate(TimeSpan.FromDays(7), report, criteria);

        result.Passed.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_TradeCountExactlyAtMinimum_Passes()
    {
        PerformanceReport report = ReportWith(totalTrades: 30, maxDrawdownFraction: 0m);
        SoakCriteria criteria = SoakCriteria.Create(minTradeCount: 30);

        SoakResult result = SoakEvaluator.Evaluate(TimeSpan.Zero, report, criteria);

        result.Passed.Should().BeTrue();
    }

    // ---- Failure ----

    [Fact]
    public void Evaluate_NullReport_Throws()
    {
        Action act = () => SoakEvaluator.Evaluate(TimeSpan.Zero, null!, SoakCriteria.Create());

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Evaluate_NullCriteria_Throws()
    {
        PerformanceReport report = ReportWith(0, 0m);

        Action act = () => SoakEvaluator.Evaluate(TimeSpan.Zero, report, null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Evaluate_NegativeElapsedDuration_Throws()
    {
        PerformanceReport report = ReportWith(0, 0m);

        Action act = () => SoakEvaluator.Evaluate(TimeSpan.FromSeconds(-1), report, SoakCriteria.Create());

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void SoakCriteria_Create_NonPositiveMinDuration_Throws()
    {
        Action act = () => SoakCriteria.Create(minDuration: TimeSpan.Zero);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void SoakCriteria_Create_NonPositiveMinTradeCount_Throws()
    {
        Action act = () => SoakCriteria.Create(minTradeCount: 0);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ---- Concurrency ----

    [Fact]
    public void Evaluate_ManyParallelCalls_AllProduceEquivalentResults()
    {
        PerformanceReport report = ReportWith(totalTrades: 50, maxDrawdownFraction: 0.05m);
        SoakCriteria criteria = SoakCriteria.Create(minDuration: TimeSpan.FromDays(5), minTradeCount: 30);
        var results = new SoakResult[20];

        Parallel.For(0, 20, i => results[i] = SoakEvaluator.Evaluate(TimeSpan.FromDays(7), report, criteria));

        results.Should().AllSatisfy(r => r.Should().BeEquivalentTo(results[0]));
    }
}
