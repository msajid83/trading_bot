using TradingBot.Domain.Backtesting;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Reporting;

/// <summary>
/// Builds a <see cref="PerformanceReport"/> from a trade history and equity curve — a pure
/// function over already-computed data, reused identically regardless of where that data came
/// from (a completed backtest, a paper-trading session, or, once a future stage adds it, real
/// live trade history). Deliberately takes the raw <c>IReadOnlyList&lt;BacktestTrade&gt;</c>/
/// <c>IReadOnlyList&lt;EquityCurvePoint&gt;</c> shape rather than a
/// <c>Backtesting.BacktestResult</c> or <c>PaperTrading.SimulatedLedgerSnapshot</c> directly, so
/// this type has no dependency on either — both of those already expose exactly this shape.
/// </summary>
public static class PerformanceReportBuilder
{
    public static PerformanceReport Build(
        IReadOnlyList<BacktestTrade> trades, IReadOnlyList<EquityCurvePoint> equityCurve, decimal startingEquity, decimal endingEquity,
        Instant periodStartUtc, Instant periodEndUtc)
    {
        Guard.AgainstNull(trades, nameof(trades));
        Guard.AgainstNull(equityCurve, nameof(equityCurve));
        Guard.AgainstNegativeOrZero(startingEquity, nameof(startingEquity));

        int totalTrades = trades.Count;
        List<decimal> wins = [.. trades.Where(t => t.RealizedPnlDelta > 0m).Select(t => t.RealizedPnlDelta)];
        List<decimal> losses = [.. trades.Where(t => t.RealizedPnlDelta < 0m).Select(t => t.RealizedPnlDelta)];

        int winningTrades = wins.Count;
        int losingTrades = losses.Count;
        Percentage winRate = totalTrades == 0 ? Percentage.Create(0m) : Percentage.Create((decimal)winningTrades / totalTrades);

        decimal totalRealizedPnl = trades.Sum(t => t.RealizedPnlDelta);
        decimal totalFees = trades.Sum(t => t.Fee);

        decimal averageWin = wins.Count == 0 ? 0m : wins.Average();
        decimal sumOfLosses = losses.Sum();
        decimal averageLoss = losses.Count == 0 ? 0m : Math.Abs(sumOfLosses) / losses.Count;
        decimal? profitFactor = sumOfLosses == 0m ? null : wins.Sum() / Math.Abs(sumOfLosses);

        decimal netReturnFraction = startingEquity == 0m ? 0m : (endingEquity - startingEquity) / startingEquity;

        Percentage maxDrawdownPercent = ComputeMaxDrawdown(equityCurve, startingEquity);

        return PerformanceReport.Create(
            periodStartUtc, periodEndUtc, startingEquity, endingEquity, totalTrades, winningTrades, losingTrades, winRate, totalRealizedPnl,
            totalFees, maxDrawdownPercent, averageWin, averageLoss, profitFactor, netReturnFraction);
    }

    private static Percentage ComputeMaxDrawdown(IReadOnlyList<EquityCurvePoint> equityCurve, decimal startingEquity)
    {
        if (equityCurve.Count == 0)
        {
            return Percentage.Create(0m);
        }

        decimal peak = startingEquity;
        decimal maxDrawdown = 0m;

        foreach (EquityCurvePoint point in equityCurve)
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
