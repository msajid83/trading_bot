using TradingBot.Domain.Backtesting;
using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Validation;

/// <summary>
/// Re-runs a backtest once per <see cref="StressScenario"/>, so a strategy's degradation under
/// adverse conditions (worse execution costs, shocked prices, or both) can be measured directly
/// rather than assumed from its normal-conditions performance alone.
/// </summary>
public static class StressTestEngine
{
    public static IReadOnlyList<StressTestResult> Run(BacktestConfig baseConfig, IReadOnlyList<StressScenario> scenarios)
    {
        Guard.AgainstNull(baseConfig, nameof(baseConfig));
        Guard.AgainstNull(scenarios, nameof(scenarios));

        var results = new List<StressTestResult>(scenarios.Count);

        foreach (StressScenario scenario in scenarios)
        {
            IReadOnlyList<Candle> shockedCandles = scenario.PriceShockFraction == 0m
                ? baseConfig.Candles
                : [.. baseConfig.Candles.Select(c => ApplyShock(c, scenario.PriceShockFraction))];

            BacktestConfig scenarioConfig = BacktestConfig.Create(
                baseConfig.Symbol,
                baseConfig.QuoteAsset,
                shockedCandles,
                baseConfig.Strategy,
                baseConfig.StrategyParameterValues,
                baseConfig.InitialEquity,
                baseConfig.Policy,
                baseConfig.Ceilings,
                baseConfig.SizingParameters,
                baseConfig.CircuitBreakerParameters,
                scenario.ExecutionConfig);

            results.Add(new StressTestResult(scenario.Name, BacktestEngine.Run(scenarioConfig)));
        }

        return results;
    }

    private static Candle ApplyShock(Candle candle, decimal shockFraction)
    {
        decimal factor = 1m + shockFraction;
        return Candle.Create(
            candle.Symbol,
            candle.Interval,
            candle.OpenTimeUtc,
            candle.CloseTimeUtc,
            candle.Open * factor,
            candle.High * factor,
            candle.Low * factor,
            candle.Close * factor,
            candle.Volume,
            candle.QuoteVolume,
            candle.TradeCount,
            candle.IsClosed);
    }
}
