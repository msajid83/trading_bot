using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Backtesting;

/// <summary>The complete, deterministic output of one <see cref="BacktestEngine.Run"/> call.</summary>
public sealed record BacktestResult
{
    private BacktestResult(
        IReadOnlyList<BacktestTrade> trades, IReadOnlyList<EquityCurvePoint> equityCurve, decimal initialEquity, decimal finalEquity,
        decimal totalFees)
    {
        Trades = trades;
        EquityCurve = equityCurve;
        InitialEquity = initialEquity;
        FinalEquity = finalEquity;
        TotalFees = totalFees;
    }

    public IReadOnlyList<BacktestTrade> Trades { get; }

    public IReadOnlyList<EquityCurvePoint> EquityCurve { get; }

    public decimal InitialEquity { get; }

    public decimal FinalEquity { get; }

    public int TotalTrades => Trades.Count;

    public int WinningTrades => Trades.Count(t => t.RealizedPnlDelta > 0m);

    /// <summary>Zero when no trades occurred, rather than dividing by zero.</summary>
    public Percentage WinRate => TotalTrades == 0 ? Percentage.Create(0m) : Percentage.Create((decimal)WinningTrades / TotalTrades);

    /// <summary>Every fee paid across the whole run — entry fills as well as exits. Not derived
    /// from <see cref="Trades"/> alone: a <see cref="BacktestTrade"/> only records exit events, so
    /// summing just those would silently omit every entry fill's fee.</summary>
    public decimal TotalFees { get; }

    /// <summary>The largest peak-to-trough decline observed anywhere in <see cref="EquityCurve"/>,
    /// not just at the end — a strategy that recovered a deep drawdown by the final bar still
    /// actually lived through that drawdown.</summary>
    public Percentage MaxDrawdownPercent
    {
        get
        {
            if (EquityCurve.Count == 0)
            {
                return Percentage.Create(0m);
            }

            decimal peak = InitialEquity;
            decimal maxDrawdown = 0m;

            foreach (EquityCurvePoint point in EquityCurve)
            {
                peak = Math.Max(peak, point.Equity);
                if (peak > 0m)
                {
                    decimal drawdown = Math.Max(0m, (peak - point.Equity) / peak);
                    maxDrawdown = Math.Max(maxDrawdown, drawdown);
                }
            }

            return Percentage.Create(Math.Min(1m, maxDrawdown));
        }
    }

    public static BacktestResult Create(
        IReadOnlyList<BacktestTrade> trades, IReadOnlyList<EquityCurvePoint> equityCurve, decimal initialEquity, decimal finalEquity,
        decimal totalFees) =>
        new(trades, equityCurve, initialEquity, finalEquity, totalFees);
}
