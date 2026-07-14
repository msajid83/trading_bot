using TradingBot.Application.LiveGating;
using TradingBot.Domain.Backtesting;
using TradingBot.Domain.LiveGating;
using TradingBot.Domain.PaperTrading;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Reporting;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;
using TradingBot.Domain.Validation;

namespace TradingBot.Application.Tests.LiveGating;

public sealed class RolloutReadinessServiceTests
{
    private static Instant At(int minute) => Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(minute));

    private static WalkForwardResult PassingWalkForward() => new([
        new WalkForwardFold(0, At(0), At(1),
            BacktestResult.Create([], [new EquityCurvePoint(At(0), 1000m), new EquityCurvePoint(At(1), 1100m)], 1000m, 1100m, totalFees: 0m)),
    ]);

    private static PerformanceReport PassingReport()
    {
        List<EquityCurvePoint> curve = [new(At(0), 10_000m), new(At(1), 10_500m)];
        List<BacktestTrade> trades = [.. Enumerable.Range(0, 40).Select(_ => new BacktestTrade(
            At(0), TradeSide.Sell, Price.Create(100m), Quantity.Create(1m), 0m, 10m, ExitReason.TakeProfit))];
        return PerformanceReportBuilder.Build(trades, curve, 10_000m, 10_500m, At(0), At(1));
    }

    [Fact]
    public void Evaluate_AllFourGatesPass_ReportIsReady()
    {
        RolloutReadinessReport report = RolloutReadinessService.Evaluate(
            PassingWalkForward(), PromotionCriteria.Create(),
            TimeSpan.FromDays(7), PassingReport(), SoakCriteria.Create(),
            TimeSpan.FromDays(7), PassingReport(), SoakCriteria.Create(),
            [], ShadowGateCriteria.Create());

        report.IsReady.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WalkForwardFailsOnly_ReportIsNotReadyAndOthersPass()
    {
        PromotionCriteria strictWalkForward = PromotionCriteria.Create(minFolds: 10);

        RolloutReadinessReport report = RolloutReadinessService.Evaluate(
            PassingWalkForward(), strictWalkForward,
            TimeSpan.FromDays(7), PassingReport(), SoakCriteria.Create(),
            TimeSpan.FromDays(7), PassingReport(), SoakCriteria.Create(),
            [], ShadowGateCriteria.Create());

        report.IsReady.Should().BeFalse();
        report.WalkForwardGate.Passed.Should().BeFalse();
        report.PaperTradingGate.Passed.Should().BeTrue();
        report.TestnetSoakGate.Passed.Should().BeTrue();
        report.ShadowGate.Passed.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_AllGatesConfiguredStrictly_AggregatesReasonsFromEveryGate()
    {
        RolloutReadinessReport report = RolloutReadinessService.Evaluate(
            PassingWalkForward(), PromotionCriteria.Create(minFolds: 10),
            TimeSpan.FromDays(1), PassingReport(), SoakCriteria.Create(minDuration: TimeSpan.FromDays(30)),
            TimeSpan.FromDays(1), PassingReport(), SoakCriteria.Create(minDuration: TimeSpan.FromDays(30)),
            [], ShadowGateCriteria.Create(minDecisionCount: 100));

        report.IsReady.Should().BeFalse();
        report.AllReasons.Should().HaveCount(4);
    }
}
