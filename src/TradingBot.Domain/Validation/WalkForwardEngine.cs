using TradingBot.Domain.Backtesting;
using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Validation;

/// <summary>
/// Splits a candle series into sequential, non-overlapping folds and runs <see cref="BacktestEngine.Run"/>
/// independently over each one. This codebase has no parameter-fitting/optimization step, so "out-of-sample"
/// here means "a temporally disjoint historical segment the strategy's fixed parameters were not tuned on" —
/// there is no in-sample fitting stage to contrast against, vacuously satisfying that half of the classic
/// walk-forward definition. What the rolling, disjoint fold structure still proves is real: whether a
/// strategy performs consistently across genuinely different historical periods rather than one favorable
/// window. See ADR 0030 for the full reasoning.
/// </summary>
public static class WalkForwardEngine
{
    /// <summary>Runs one independent backtest per fold. Every fold starts from
    /// <paramref name="template"/>'s own <c>InitialEquity</c> — folds are not chained, so a bad early fold
    /// cannot depress a later fold's own score. The final fold absorbs any remainder candles left over from
    /// integer-dividing the series, so every candle is covered by exactly one fold.</summary>
    public static WalkForwardResult Run(BacktestConfig template, int foldCount)
    {
        Guard.AgainstNull(template, nameof(template));
        Guard.AgainstNegativeOrZero(foldCount, nameof(foldCount));

        IReadOnlyList<Candle> candles = template.Candles;
        if (candles.Count < foldCount)
        {
            throw new ArgumentException(
                $"candles.Count ({candles.Count}) must be at least foldCount ({foldCount}) so every fold has at least one candle.",
                nameof(foldCount));
        }

        int foldSize = candles.Count / foldCount;
        var folds = new List<WalkForwardFold>(foldCount);

        for (int f = 0; f < foldCount; f++)
        {
            int start = f * foldSize;
            int end = f == foldCount - 1 ? candles.Count : start + foldSize;
            List<Candle> foldCandles = candles.Skip(start).Take(end - start).ToList();

            BacktestConfig foldConfig = BacktestConfig.Create(
                template.Symbol,
                template.QuoteAsset,
                foldCandles,
                template.Strategy,
                template.StrategyParameterValues,
                template.InitialEquity,
                template.Policy,
                template.Ceilings,
                template.SizingParameters,
                template.CircuitBreakerParameters,
                template.ExecutionConfig);

            BacktestResult result = BacktestEngine.Run(foldConfig);
            folds.Add(new WalkForwardFold(f, foldCandles[0].OpenTimeUtc, foldCandles[^1].CloseTimeUtc, result));
        }

        return new WalkForwardResult(folds);
    }
}
