using TradingBot.Domain.Backtesting;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Validation;

/// <summary>One adverse condition to re-run a backtest under, via <see cref="StressTestEngine"/>.</summary>
public sealed record StressScenario
{
    private StressScenario(string name, SimulatedExecutionConfig executionConfig, decimal priceShockFraction)
    {
        Name = name;
        ExecutionConfig = executionConfig;
        PriceShockFraction = priceShockFraction;
    }

    public string Name { get; }

    /// <summary>Typically a worsened version of the base run's fees/spread/slippage/liquidity, to
    /// model degraded execution conditions (e.g. a liquidity crunch) rather than degraded price
    /// action alone.</summary>
    public SimulatedExecutionConfig ExecutionConfig { get; }

    /// <summary>A multiplicative shock applied to every candle's OHLC, e.g. -0.2m for a 20% crash
    /// or +0.2m for a 20% spike. 0m leaves prices unchanged (an execution-only stress scenario).</summary>
    public decimal PriceShockFraction { get; }

    public static StressScenario Create(string name, SimulatedExecutionConfig executionConfig, decimal priceShockFraction = 0m)
    {
        Guard.AgainstNullOrWhiteSpace(name, nameof(name));
        Guard.AgainstNull(executionConfig, nameof(executionConfig));

        if (priceShockFraction <= -1m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(priceShockFraction), priceShockFraction, "priceShockFraction must be greater than -1 (prices cannot fall to zero or below).");
        }

        return new StressScenario(name, executionConfig, priceShockFraction);
    }
}
