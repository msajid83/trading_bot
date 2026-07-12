using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Validation;

/// <summary>
/// Bootstrap-resamples a completed backtest's per-trade realized PnL sequence to estimate the
/// distribution of outcomes a strategy's edge could plausibly have produced, rather than trusting
/// the single historical ordering of trades that actually occurred. This is the one deliberately
/// stochastic engine in the validation suite — every other engine in <c>Domain.Validation</c> and
/// <c>Domain.Backtesting</c> is a fixed calculation with no randomness at all (see ADR 0029). A
/// caller-supplied seed makes a given call fully reproducible: the same PnL sequence, count, and
/// seed always produce the same resampled paths and the same percentiles.
/// </summary>
public static class MonteCarloEngine
{
    public static MonteCarloResult Simulate(IReadOnlyList<decimal> tradePnLs, decimal initialEquity, int simulationCount, int seed)
    {
        Guard.AgainstNull(tradePnLs, nameof(tradePnLs));
        Guard.AgainstNegativeOrZero(simulationCount, nameof(simulationCount));
        Guard.AgainstNegativeOrZero(initialEquity, nameof(initialEquity));

        if (tradePnLs.Count == 0)
        {
            throw new ArgumentException("tradePnLs must not be empty.", nameof(tradePnLs));
        }

        var random = new Random(seed);
        var finalEquities = new List<decimal>(simulationCount);
        var maxDrawdowns = new List<decimal>(simulationCount);

        for (int s = 0; s < simulationCount; s++)
        {
            decimal equity = initialEquity;
            decimal peak = initialEquity;
            decimal maxDrawdown = 0m;

            for (int t = 0; t < tradePnLs.Count; t++)
            {
                decimal pnl = tradePnLs[random.Next(tradePnLs.Count)];
                equity += pnl;
                peak = Math.Max(peak, equity);
                if (peak > 0m)
                {
                    maxDrawdown = Math.Max(maxDrawdown, (peak - equity) / peak);
                }
            }

            finalEquities.Add(equity);
            maxDrawdowns.Add(maxDrawdown);
        }

        finalEquities.Sort();
        maxDrawdowns.Sort();

        return new MonteCarloResult(
            simulationCount,
            Percentile(finalEquities, 5),
            Percentile(finalEquities, 50),
            Percentile(finalEquities, 95),
            Percentile(maxDrawdowns, 5),
            Percentile(maxDrawdowns, 50),
            Percentile(maxDrawdowns, 95));
    }

    private static decimal Percentile(List<decimal> sortedValues, int percentile)
    {
        int index = (int)Math.Clamp(Math.Round(percentile / 100m * (sortedValues.Count - 1)), 0, sortedValues.Count - 1);
        return sortedValues[index];
    }
}
