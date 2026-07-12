using System.Globalization;
using TradingBot.Domain.Backtesting;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Validation;

/// <summary>
/// Re-runs a backtest with one strategy parameter perturbed by a fixed fraction, to see how much
/// the result moves. A strategy whose result swings wildly for a small parameter nudge is a
/// classic overfitting signature — its apparent edge is likely an artifact of having been tuned to
/// one exact value rather than a robust behavior that holds across nearby values.
/// </summary>
public static class SensitivityAnalyzer
{
    /// <summary>Perturbs <paramref name="parameterName"/> by <paramref name="perturbationFraction"/>
    /// (e.g. 0.1m for +10%, -0.1m for -10%) and re-runs the backtest. The parameter must already be
    /// present in <paramref name="baseConfig"/>'s <c>StrategyParameterValues</c> and parse as a
    /// <c>decimal</c> — this analyzer only perturbs numeric parameters.</summary>
    public static SensitivityResult Analyze(BacktestConfig baseConfig, string parameterName, decimal perturbationFraction)
    {
        Guard.AgainstNull(baseConfig, nameof(baseConfig));
        Guard.AgainstNullOrWhiteSpace(parameterName, nameof(parameterName));

        if (!baseConfig.StrategyParameterValues.TryGetValue(parameterName, out string? rawValue)
            || !decimal.TryParse(rawValue, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal baseValue))
        {
            throw new ArgumentException(
                $"Parameter '{parameterName}' is not present in the base config or is not numeric.", nameof(parameterName));
        }

        decimal perturbedValue = baseValue * (1m + perturbationFraction);

        var perturbedParameters = new Dictionary<string, string>(baseConfig.StrategyParameterValues)
        {
            [parameterName] = perturbedValue.ToString(CultureInfo.InvariantCulture),
        };

        BacktestConfig perturbedConfig = BacktestConfig.Create(
            baseConfig.Symbol,
            baseConfig.QuoteAsset,
            baseConfig.Candles,
            baseConfig.Strategy,
            perturbedParameters,
            baseConfig.InitialEquity,
            baseConfig.Policy,
            baseConfig.Ceilings,
            baseConfig.SizingParameters,
            baseConfig.CircuitBreakerParameters,
            baseConfig.ExecutionConfig);

        BacktestResult baseResult = BacktestEngine.Run(baseConfig);
        BacktestResult perturbedResult = BacktestEngine.Run(perturbedConfig);

        decimal percentChange = baseResult.FinalEquity == 0m
            ? 0m
            : (perturbedResult.FinalEquity - baseResult.FinalEquity) / baseResult.FinalEquity;

        return new SensitivityResult(parameterName, perturbationFraction, baseResult.FinalEquity, perturbedResult.FinalEquity, percentChange);
    }

    /// <summary>Runs <see cref="Analyze"/> once per parameter name, at the same perturbation fraction.</summary>
    public static IReadOnlyList<SensitivityResult> AnalyzeMany(
        BacktestConfig baseConfig, IReadOnlyList<string> parameterNames, decimal perturbationFraction)
    {
        Guard.AgainstNull(parameterNames, nameof(parameterNames));
        return [.. parameterNames.Select(name => Analyze(baseConfig, name, perturbationFraction))];
    }
}
