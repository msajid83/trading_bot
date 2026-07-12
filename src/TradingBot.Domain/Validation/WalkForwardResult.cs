using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Validation;

/// <summary>
/// The aggregated output of <see cref="WalkForwardEngine.Run"/> across every fold. All summary
/// figures favor the conservative read of the fold set rather than an optimistic average: the
/// worst per-fold drawdown, not the mean one, and a stability score built from how many folds
/// were merely profitable, not how large the average return was.
/// </summary>
public sealed record WalkForwardResult(IReadOnlyList<WalkForwardFold> Folds)
{
    public int TotalFolds => Folds.Count;

    public int ProfitableFolds => Folds.Count(f => f.Result.FinalEquity > f.Result.InitialEquity);

    /// <summary>Fraction of folds that ended profitable. A strategy whose out-of-sample edge is
    /// real should hold up across most disjoint historical segments, not just one lucky window;
    /// this is deliberately a pass/fail-per-fold count rather than an average-return figure,
    /// which a single outlier fold could distort.</summary>
    public Percentage StabilityScore =>
        TotalFolds == 0 ? Percentage.Create(0m) : Percentage.Create((decimal)ProfitableFolds / TotalFolds);

    public int TotalTrades => Folds.Sum(f => f.Result.TotalTrades);

    public int TotalWinningTrades => Folds.Sum(f => f.Result.WinningTrades);

    public Percentage AggregateWinRate =>
        TotalTrades == 0 ? Percentage.Create(0m) : Percentage.Create((decimal)TotalWinningTrades / TotalTrades);

    /// <summary>The single worst drawdown observed in any fold — a promotion decision should be
    /// bound by the worst historical segment a strategy actually faced, not the average one.</summary>
    public Percentage WorstDrawdown =>
        TotalFolds == 0 ? Percentage.Create(0m) : Percentage.Create(Folds.Max(f => f.Result.MaxDrawdownPercent.Value));
}
