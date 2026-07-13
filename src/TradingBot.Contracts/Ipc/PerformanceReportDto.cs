namespace TradingBot.Contracts.Ipc;

/// <summary>One P&amp;L/risk report — mirrors <c>Domain.Reporting.PerformanceReport</c>. Fields
/// bounded to [0, 1] in the Domain type (win rate, max drawdown) travel as plain decimals here,
/// consistent with every other Contracts DTO's "primitives only" rule.</summary>
public sealed record PerformanceReportDto
{
    public required DateTimeOffset PeriodStartUtc { get; init; }

    public required DateTimeOffset PeriodEndUtc { get; init; }

    public required decimal StartingEquity { get; init; }

    public required decimal EndingEquity { get; init; }

    public required int TotalTrades { get; init; }

    public required int WinningTrades { get; init; }

    public required int LosingTrades { get; init; }

    public required decimal WinRate { get; init; }

    public required decimal TotalRealizedPnl { get; init; }

    public required decimal TotalFees { get; init; }

    public required decimal MaxDrawdownPercent { get; init; }

    public required decimal AverageWin { get; init; }

    public required decimal AverageLoss { get; init; }

    public decimal? ProfitFactor { get; init; }

    public required decimal NetReturnFraction { get; init; }
}
