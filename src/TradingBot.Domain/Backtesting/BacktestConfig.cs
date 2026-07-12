using TradingBot.Domain.Candles;
using TradingBot.Domain.CircuitBreakers;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Sizing;
using TradingBot.Domain.Strategies;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Backtesting;

/// <summary>
/// Everything <see cref="BacktestEngine.Run"/> needs for one deterministic backtest: a single
/// strategy against a single symbol's historical candle series, one position open at a time.
/// Reuses <c>Sizing.PositionSizingParameters</c> and <c>CircuitBreakers.CircuitBreakerParameters</c>
/// directly — the same configuration shapes stages 23/24 already built, not backtest-specific
/// duplicates of them. Pre-trade risk (stage 22) is deliberately not part of this pipeline; see
/// <see cref="BacktestEngine"/>'s own doc comment for why.
/// </summary>
public sealed record BacktestConfig
{
    private BacktestConfig(
        Symbol symbol,
        Asset quoteAsset,
        IReadOnlyList<Candle> candles,
        IStrategy strategy,
        IReadOnlyDictionary<string, string> strategyParameterValues,
        decimal initialEquity,
        TradingPolicy policy,
        SafetyCeilings ceilings,
        PositionSizingParameters sizingParameters,
        CircuitBreakerParameters circuitBreakerParameters,
        SimulatedExecutionConfig executionConfig)
    {
        Symbol = symbol;
        QuoteAsset = quoteAsset;
        Candles = candles;
        Strategy = strategy;
        StrategyParameterValues = strategyParameterValues;
        InitialEquity = initialEquity;
        Policy = policy;
        Ceilings = ceilings;
        SizingParameters = sizingParameters;
        CircuitBreakerParameters = circuitBreakerParameters;
        ExecutionConfig = executionConfig;
    }

    public Symbol Symbol { get; }

    /// <summary>Asset commissions/PnL are denominated in — purely a reporting label in a
    /// backtest, since no real balance is ever touched.</summary>
    public Asset QuoteAsset { get; }

    /// <summary>Must be sorted strictly ascending by <see cref="Candle.OpenTimeUtc"/> — validated
    /// at construction, not re-checked on every <see cref="BacktestEngine.Run"/> call.</summary>
    public IReadOnlyList<Candle> Candles { get; }

    public IStrategy Strategy { get; }

    public IReadOnlyDictionary<string, string> StrategyParameterValues { get; }

    public decimal InitialEquity { get; }

    public TradingPolicy Policy { get; }

    public SafetyCeilings Ceilings { get; }

    public PositionSizingParameters SizingParameters { get; }

    public CircuitBreakerParameters CircuitBreakerParameters { get; }

    public SimulatedExecutionConfig ExecutionConfig { get; }

    public static BacktestConfig Create(
        Symbol symbol,
        Asset quoteAsset,
        IReadOnlyList<Candle> candles,
        IStrategy strategy,
        IReadOnlyDictionary<string, string> strategyParameterValues,
        decimal initialEquity,
        TradingPolicy policy,
        SafetyCeilings ceilings,
        PositionSizingParameters sizingParameters,
        CircuitBreakerParameters circuitBreakerParameters,
        SimulatedExecutionConfig executionConfig)
    {
        Guard.AgainstNull(candles, nameof(candles));
        Guard.AgainstNull(strategy, nameof(strategy));
        Guard.AgainstNull(strategyParameterValues, nameof(strategyParameterValues));

        if (candles.Count == 0)
        {
            throw new ArgumentException("candles must not be empty.", nameof(candles));
        }

        for (int i = 1; i < candles.Count; i++)
        {
            if (candles[i].OpenTimeUtc.Value <= candles[i - 1].OpenTimeUtc.Value)
            {
                throw new ArgumentException(
                    $"candles must be strictly ascending by OpenTimeUtc; index {i} ({candles[i].OpenTimeUtc}) does not follow index {i - 1} ({candles[i - 1].OpenTimeUtc}).",
                    nameof(candles));
            }
        }

        Guard.AgainstNegativeOrZero(initialEquity, nameof(initialEquity));

        return new BacktestConfig(
            symbol, quoteAsset, candles, strategy, strategyParameterValues, initialEquity, policy, ceilings, sizingParameters,
            circuitBreakerParameters, executionConfig);
    }
}
