using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Backtesting;

/// <summary>
/// Pure, deterministic formulas turning a reference bar price into a simulated fill — no
/// synthetic order book, no randomness, just fixed spread/slippage/fee/liquidity assumptions from
/// <see cref="SimulatedExecutionConfig"/>. Every formula here is the same regardless of how many
/// times or in what order it is called, which is the entire mechanism behind
/// <see cref="BacktestEngine"/>'s reproducibility guarantee — there is nothing stochastic to seed.
/// </summary>
public static class ExecutionSimulator
{
    /// <summary>Applies spread and slippage unfavorably to <paramref name="referencePrice"/>: a
    /// buy pays more, a sell receives less, always working against the position being taken.</summary>
    public static decimal SimulateFillPrice(decimal referencePrice, TradeSide side, SimulatedExecutionConfig config)
    {
        decimal adverseBasisPoints = (config.SpreadBasisPoints / 2m) + config.SlippageBasisPoints;
        decimal adjustment = referencePrice * (adverseBasisPoints / 10_000m);

        return side == TradeSide.Buy ? referencePrice + adjustment : referencePrice - adjustment;
    }

    /// <summary>Caps a requested fill quantity to the configured fraction of the bar's own
    /// volume — the liquidity constraint behind partial fills.</summary>
    public static decimal ComputeFillableQuantity(decimal requestedQuantity, decimal barVolume, Percentage maxFillFraction)
    {
        decimal capacity = barVolume * maxFillFraction.Value;
        return Math.Max(0m, Math.Min(requestedQuantity, capacity));
    }

    public static decimal ComputeFee(decimal notional, decimal feeRateBasisPoints) => notional * (feeRateBasisPoints / 10_000m);
}
