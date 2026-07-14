using TradingBot.Domain.Primitives;
using TradingBot.Domain.Reporting;

namespace TradingBot.Domain.LiveGating;

/// <summary>
/// Decides whether a sustained observation period — paper trading or a Testnet soak, the same
/// evaluation shape applied to two different live-gating steps — clears its
/// <see cref="SoakCriteria"/> thresholds. Deliberately takes a <see cref="PerformanceReport"/>
/// rather than raw trade/equity-curve lists directly: <c>Reporting.PerformanceReportBuilder</c>
/// (stage 34) already computes trade count and max drawdown from exactly the
/// <c>Backtesting.BacktestTrade</c>/<c>EquityCurvePoint</c> shape both
/// <c>PaperTrading.SimulatedLedgerSnapshot</c> and a Testnet trade history share, so this evaluator
/// has zero duplicate statistics logic of its own.
/// </summary>
public static class SoakEvaluator
{
    public static SoakResult Evaluate(TimeSpan elapsedDuration, PerformanceReport report, SoakCriteria criteria)
    {
        Guard.AgainstNull(report, nameof(report));
        Guard.AgainstNull(criteria, nameof(criteria));

        if (elapsedDuration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsedDuration), elapsedDuration, "Value must not be negative.");
        }

        var reasons = new List<string>();

        if (criteria.MinDuration is { } minDuration && elapsedDuration < minDuration)
        {
            reasons.Add($"Elapsed soak duration ({elapsedDuration}) is below the required minimum ({minDuration}).");
        }

        if (criteria.MinTradeCount is { } minTrades && report.TotalTrades < minTrades)
        {
            reasons.Add($"Total trades ({report.TotalTrades}) is below the required minimum ({minTrades}).");
        }

        if (criteria.MaxDrawdown is { } maxDrawdown && report.MaxDrawdownPercent.Value > maxDrawdown.Value)
        {
            reasons.Add($"Max drawdown ({report.MaxDrawdownPercent}) exceeds the allowed maximum ({maxDrawdown}).");
        }

        return new SoakResult(reasons.Count == 0, reasons);
    }
}
