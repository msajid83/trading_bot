using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Backtesting;

/// <summary>
/// Deterministic execution-cost model for <see cref="BacktestEngine"/> — every field is a fixed
/// formula input, never a random draw, which is what makes a backtest run reproducible without
/// needing a seeded PRNG at all: the same candles and the same config always produce the same
/// fills. "Fees, spread, slippage, latency, partial fills" from stage 28's objective are exactly
/// the five fields below.
/// </summary>
public sealed record SimulatedExecutionConfig
{
    private SimulatedExecutionConfig(
        decimal feeRateBasisPoints, decimal spreadBasisPoints, decimal slippageBasisPoints, int latencyBars, Percentage maxFillFractionOfBarVolume)
    {
        FeeRateBasisPoints = feeRateBasisPoints;
        SpreadBasisPoints = spreadBasisPoints;
        SlippageBasisPoints = slippageBasisPoints;
        LatencyBars = latencyBars;
        MaxFillFractionOfBarVolume = maxFillFractionOfBarVolume;
    }

    /// <summary>Commission charged on every fill's notional value.</summary>
    public decimal FeeRateBasisPoints { get; }

    /// <summary>Simulated bid/ask spread — no synthetic order book exists in a backtest, so this
    /// is applied directly as an unfavorable price adjustment (a buy pays half the spread more, a
    /// sell receives half the spread less) around the reference bar price.</summary>
    public decimal SpreadBasisPoints { get; }

    /// <summary>Additional adverse price impact beyond the spread, applied the same
    /// unfavorable direction.</summary>
    public decimal SlippageBasisPoints { get; }

    /// <summary>How many bars after the strategy's decision bar the entry order's fill is
    /// attempted — modeling the delay between deciding to trade and the order actually reaching
    /// the exchange. Exits are not delayed the same way (see <see cref="BacktestEngine"/>'s own
    /// doc comment for why).</summary>
    public int LatencyBars { get; }

    /// <summary>The largest fraction of a single bar's OHLCV volume the simulated order is
    /// allowed to consume — the liquidity constraint behind partial fills. A requested quantity
    /// larger than this fraction fills partially and carries the remainder to subsequent bars.</summary>
    public Percentage MaxFillFractionOfBarVolume { get; }

    public static SimulatedExecutionConfig Create(
        decimal feeRateBasisPoints, decimal spreadBasisPoints, decimal slippageBasisPoints, int latencyBars, Percentage maxFillFractionOfBarVolume)
    {
        if (feeRateBasisPoints < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(feeRateBasisPoints), feeRateBasisPoints, "Value must not be negative.");
        }

        if (spreadBasisPoints < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(spreadBasisPoints), spreadBasisPoints, "Value must not be negative.");
        }

        if (slippageBasisPoints < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(slippageBasisPoints), slippageBasisPoints, "Value must not be negative.");
        }

        if (latencyBars < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(latencyBars), latencyBars, "Value must be at least 1 — a fill on the same bar as the decision is look-ahead.");
        }

        if (maxFillFractionOfBarVolume.Value <= 0m)
        {
            throw new ArgumentException("maxFillFractionOfBarVolume must be strictly positive.", nameof(maxFillFractionOfBarVolume));
        }

        return new SimulatedExecutionConfig(feeRateBasisPoints, spreadBasisPoints, slippageBasisPoints, latencyBars, maxFillFractionOfBarVolume);
    }
}
