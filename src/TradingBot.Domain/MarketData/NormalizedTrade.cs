using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.MarketData;

/// <summary>
/// One trade in the single canonical shape the candle engine (and any future consumer) works
/// with, regardless of which raw stream it came from — <see cref="TradeEvent"/> (<c>@trade</c>)
/// or <see cref="AggregateTradeEvent"/> (<c>@aggTrade</c>) both normalize into this. Consumers
/// that only care "a trade happened, at this price/quantity/time" should depend on this type, not
/// on which wire stream produced it.
/// </summary>
public sealed record NormalizedTrade
{
    private NormalizedTrade(Symbol symbol, long sourceTradeId, decimal price, decimal quantity, Instant tradeTimeUtc, bool isBuyerMarketMaker)
    {
        Symbol = symbol;
        SourceTradeId = sourceTradeId;
        Price = price;
        Quantity = quantity;
        TradeTimeUtc = tradeTimeUtc;
        IsBuyerMarketMaker = isBuyerMarketMaker;
    }

    public Symbol Symbol { get; }

    /// <summary>The originating trade or aggregate-trade ID — kept for traceability back to the
    /// raw event, not used for ordering (see <c>Candles.CandleSeries</c>, which orders by
    /// <see cref="TradeTimeUtc"/>).</summary>
    public long SourceTradeId { get; }

    public decimal Price { get; }

    public decimal Quantity { get; }

    public Instant TradeTimeUtc { get; }

    public bool IsBuyerMarketMaker { get; }

    public static NormalizedTrade Create(Symbol symbol, long sourceTradeId, decimal price, decimal quantity, Instant tradeTimeUtc, bool isBuyerMarketMaker)
    {
        Guard.AgainstNegativeOrZero(price, nameof(price));
        Guard.AgainstNegativeOrZero(quantity, nameof(quantity));

        return new NormalizedTrade(symbol, sourceTradeId, price, quantity, tradeTimeUtc, isBuyerMarketMaker);
    }
}
