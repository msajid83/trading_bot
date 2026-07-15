using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Futures;

/// <summary>
/// One reading of Binance's USDS-M futures <c>/fapi/v1/premiumIndex</c> endpoint: the mark price
/// (used for liquidation/unrealized-PnL calculation, distinct from the last-traded price),
/// the index price it's anchored to, and the funding rate currently in effect. Bundled into one
/// sample because Binance itself returns all three from a single request — splitting them into
/// separate value objects would misrepresent them as independently-observed readings when they
/// share one <see cref="ObservedAtUtc"/> timestamp.
/// </summary>
public sealed record MarkPriceSample
{
    private MarkPriceSample(
        Symbol symbol, decimal markPrice, decimal indexPrice, decimal estimatedSettlePrice,
        decimal lastFundingRate, Instant nextFundingTimeUtc, Instant observedAtUtc)
    {
        Symbol = symbol;
        MarkPrice = markPrice;
        IndexPrice = indexPrice;
        EstimatedSettlePrice = estimatedSettlePrice;
        LastFundingRate = lastFundingRate;
        NextFundingTimeUtc = nextFundingTimeUtc;
        ObservedAtUtc = observedAtUtc;
    }

    public Symbol Symbol { get; }

    public decimal MarkPrice { get; }

    public decimal IndexPrice { get; }

    /// <summary>Only meaningful for a dated (non-perpetual) contract; zero for a perpetual.</summary>
    public decimal EstimatedSettlePrice { get; }

    /// <summary>The funding rate applied at the most recent funding interval — can be negative
    /// (shorts pay longs).</summary>
    public decimal LastFundingRate { get; }

    public Instant NextFundingTimeUtc { get; }

    public Instant ObservedAtUtc { get; }

    public static MarkPriceSample Create(
        Symbol symbol, decimal markPrice, decimal indexPrice, decimal estimatedSettlePrice,
        decimal lastFundingRate, Instant nextFundingTimeUtc, Instant observedAtUtc)
    {
        Guard.AgainstNegative(markPrice, nameof(markPrice));
        Guard.AgainstNegative(indexPrice, nameof(indexPrice));
        Guard.AgainstNegative(estimatedSettlePrice, nameof(estimatedSettlePrice));

        return new MarkPriceSample(symbol, markPrice, indexPrice, estimatedSettlePrice, lastFundingRate, nextFundingTimeUtc, observedAtUtc);
    }
}
