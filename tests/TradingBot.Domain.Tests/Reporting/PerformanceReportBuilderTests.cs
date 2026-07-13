using TradingBot.Domain.Backtesting;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Reporting;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Reporting;

public sealed class PerformanceReportBuilderTests
{
    private static readonly Instant Start = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private static readonly Instant End = Instant.FromUtc(new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero));

    private static BacktestTrade Trade(decimal realizedPnlDelta, decimal fee = 1m) => new(
        Start, TradeSide.Sell, Price.Create(50_000m), Quantity.Create(0.01m), fee, realizedPnlDelta, ExitReason.TakeProfit);

    // ---- Normal ----

    [Fact]
    public void Build_MixOfWinsAndLosses_ComputesCorrectTotals()
    {
        List<BacktestTrade> trades = [Trade(100m), Trade(-50m), Trade(200m), Trade(-25m)];

        PerformanceReport report = PerformanceReportBuilder.Build(trades, [], 10_000m, 10_225m, Start, End);

        report.TotalTrades.Should().Be(4);
        report.WinningTrades.Should().Be(2);
        report.LosingTrades.Should().Be(2);
        report.WinRate.Value.Should().Be(0.5m);
        report.TotalRealizedPnl.Should().Be(225m);
        report.TotalFees.Should().Be(4m);
        report.AverageWin.Should().Be(150m);
        report.AverageLoss.Should().Be(37.5m);
        report.ProfitFactor.Should().Be(300m / 75m);
        report.NetReturnFraction.Should().Be(0.0225m);
    }

    [Fact]
    public void Build_NoLosses_ProfitFactorIsNull()
    {
        List<BacktestTrade> trades = [Trade(100m), Trade(50m)];

        PerformanceReport report = PerformanceReportBuilder.Build(trades, [], 10_000m, 10_150m, Start, End);

        report.ProfitFactor.Should().BeNull("profit factor is undefined (division by zero) when there are no losing trades");
    }

    [Fact]
    public void Build_EquityCurveWithADrawdown_ComputesMaxDrawdownPercent()
    {
        List<EquityCurvePoint> equityCurve =
        [
            new(Start, 10_000m),
            new(Start, 12_000m),
            new(Start, 9_000m),
            new(Start, 11_000m),
        ];

        PerformanceReport report = PerformanceReportBuilder.Build([], equityCurve, 10_000m, 11_000m, Start, End);

        report.MaxDrawdownPercent.Value.Should().Be(0.25m);
    }

    // ---- Boundary ----

    [Fact]
    public void Build_NoTrades_ReturnsZeroedStatisticsWithoutThrowing()
    {
        PerformanceReport report = PerformanceReportBuilder.Build([], [], 10_000m, 10_000m, Start, End);

        report.TotalTrades.Should().Be(0);
        report.WinRate.Value.Should().Be(0m);
        report.AverageWin.Should().Be(0m);
        report.AverageLoss.Should().Be(0m);
        report.ProfitFactor.Should().BeNull();
        report.NetReturnFraction.Should().Be(0m);
    }

    [Fact]
    public void Build_EmptyEquityCurve_MaxDrawdownIsZero()
    {
        PerformanceReport report = PerformanceReportBuilder.Build([Trade(10m)], [], 10_000m, 10_010m, Start, End);

        report.MaxDrawdownPercent.Value.Should().Be(0m);
    }

    // ---- Failure ----

    [Fact]
    public void Build_NullTrades_Throws()
    {
        Action act = () => PerformanceReportBuilder.Build(null!, [], 10_000m, 10_000m, Start, End);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Build_NullEquityCurve_Throws()
    {
        Action act = () => PerformanceReportBuilder.Build([], null!, 10_000m, 10_000m, Start, End);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Build_ZeroStartingEquity_Throws()
    {
        Action act = () => PerformanceReportBuilder.Build([], [], 0m, 0m, Start, End);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Build_NegativeStartingEquity_Throws()
    {
        Action act = () => PerformanceReportBuilder.Build([], [], -1m, 0m, Start, End);

        act.Should().Throw<ArgumentException>();
    }
}
