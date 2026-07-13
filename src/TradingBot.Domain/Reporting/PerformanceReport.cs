using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Reporting;

/// <summary>
/// A P&amp;L/risk summary over one period — built by <see cref="PerformanceReportBuilder"/> from
/// any trade history and equity curve sharing <c>Backtesting.BacktestTrade</c>/
/// <c>EquityCurvePoint</c>'s shape, which both <c>Backtesting.BacktestResult</c> (stage 28) and
/// <c>PaperTrading.SimulatedLedgerSnapshot</c> (stage 30) already use. <see cref="NetReturnFraction"/>
/// and <see cref="ProfitFactor"/> are plain <c>decimal</c>, not <see cref="Percentage"/>, since
/// both can be negative or exceed 1 — outside <see cref="Percentage"/>'s deliberately bounded
/// [0, 1] range (the same reasoning <c>Validation.SensitivityResult</c> already applied).
/// </summary>
public sealed record PerformanceReport
{
    private PerformanceReport(
        Instant periodStartUtc, Instant periodEndUtc, decimal startingEquity, decimal endingEquity, int totalTrades, int winningTrades,
        int losingTrades, Percentage winRate, decimal totalRealizedPnl, decimal totalFees, Percentage maxDrawdownPercent,
        decimal averageWin, decimal averageLoss, decimal? profitFactor, decimal netReturnFraction)
    {
        PeriodStartUtc = periodStartUtc;
        PeriodEndUtc = periodEndUtc;
        StartingEquity = startingEquity;
        EndingEquity = endingEquity;
        TotalTrades = totalTrades;
        WinningTrades = winningTrades;
        LosingTrades = losingTrades;
        WinRate = winRate;
        TotalRealizedPnl = totalRealizedPnl;
        TotalFees = totalFees;
        MaxDrawdownPercent = maxDrawdownPercent;
        AverageWin = averageWin;
        AverageLoss = averageLoss;
        ProfitFactor = profitFactor;
        NetReturnFraction = netReturnFraction;
    }

    public Instant PeriodStartUtc { get; }

    public Instant PeriodEndUtc { get; }

    public decimal StartingEquity { get; }

    public decimal EndingEquity { get; }

    public int TotalTrades { get; }

    public int WinningTrades { get; }

    public int LosingTrades { get; }

    public Percentage WinRate { get; }

    public decimal TotalRealizedPnl { get; }

    public decimal TotalFees { get; }

    public Percentage MaxDrawdownPercent { get; }

    /// <summary>Zero when there were no winning trades.</summary>
    public decimal AverageWin { get; }

    /// <summary>Zero (not negative) when there were no losing trades — the magnitude of the average loss.</summary>
    public decimal AverageLoss { get; }

    /// <summary>Sum of winning trades' P&amp;L divided by the magnitude of losing trades' P&amp;L.
    /// <see langword="null"/> when there were no losing trades (the ratio is undefined, not infinite).</summary>
    public decimal? ProfitFactor { get; }

    /// <summary>(EndingEquity - StartingEquity) / StartingEquity, e.g. 0.1m for a 10% gain, -0.05m for a 5% loss.</summary>
    public decimal NetReturnFraction { get; }

    public static PerformanceReport Create(
        Instant periodStartUtc, Instant periodEndUtc, decimal startingEquity, decimal endingEquity, int totalTrades, int winningTrades,
        int losingTrades, Percentage winRate, decimal totalRealizedPnl, decimal totalFees, Percentage maxDrawdownPercent,
        decimal averageWin, decimal averageLoss, decimal? profitFactor, decimal netReturnFraction) =>
        new(
            periodStartUtc, periodEndUtc, startingEquity, endingEquity, totalTrades, winningTrades, losingTrades, winRate, totalRealizedPnl,
            totalFees, maxDrawdownPercent, averageWin, averageLoss, profitFactor, netReturnFraction);
}
