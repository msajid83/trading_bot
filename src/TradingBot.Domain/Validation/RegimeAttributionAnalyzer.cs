using TradingBot.Domain.Backtesting;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Validation;

/// <summary>
/// Groups a backtest's closed trades by the <see cref="MarketRegime"/> that was active when each
/// one exited, so a strategy's edge can be attributed to the conditions it actually works in
/// rather than reported as one flat aggregate number. Deliberately takes an already-computed
/// regime-per-bar map rather than classifying regimes itself: <see cref="MarketRegimeClassifier"/>
/// needs its own evidence inputs (stage 16), which are a concern of whatever produced the
/// candle/indicator data, not of this attribution step.
/// </summary>
public static class RegimeAttributionAnalyzer
{
    /// <summary>Trades whose <see cref="BacktestTrade.ExitTimeUtc"/> has no entry in
    /// <paramref name="regimeByBarCloseTimeUtc"/> are excluded — there is no regime to attribute
    /// them to, and silently bucketing them under an arbitrary regime would misrepresent the
    /// breakdown.</summary>
    public static IReadOnlyList<RegimeAttributionEntry> Attribute(
        IReadOnlyList<BacktestTrade> trades, IReadOnlyDictionary<Instant, MarketRegime> regimeByBarCloseTimeUtc)
    {
        Guard.AgainstNull(trades, nameof(trades));
        Guard.AgainstNull(regimeByBarCloseTimeUtc, nameof(regimeByBarCloseTimeUtc));

        return [.. trades
            .Where(t => regimeByBarCloseTimeUtc.ContainsKey(t.ExitTimeUtc))
            .GroupBy(t => regimeByBarCloseTimeUtc[t.ExitTimeUtc])
            .Select(g =>
            {
                int count = g.Count();
                int wins = g.Count(t => t.RealizedPnlDelta > 0m);
                return new RegimeAttributionEntry(
                    g.Key, count, g.Sum(t => t.RealizedPnlDelta), Percentage.Create(count == 0 ? 0m : (decimal)wins / count));
            })];
    }
}
