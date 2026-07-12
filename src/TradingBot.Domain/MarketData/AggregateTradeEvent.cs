using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.MarketData;

/// <summary>One aggregated trade from Binance's <c>&lt;symbol&gt;@aggTrade</c> stream — trades
/// filled at the same price and time by the same taker order are combined into a single
/// event.</summary>
public sealed record AggregateTradeEvent : MarketDataEvent
{
    private AggregateTradeEvent(
        Symbol symbol, Instant eventTimeUtc, long aggregateTradeId, decimal price, decimal quantity,
        long firstTradeId, long lastTradeId, Instant tradeTimeUtc, bool isBuyerMarketMaker)
        : base(symbol, eventTimeUtc)
    {
        AggregateTradeId = aggregateTradeId;
        Price = price;
        Quantity = quantity;
        FirstTradeId = firstTradeId;
        LastTradeId = lastTradeId;
        TradeTimeUtc = tradeTimeUtc;
        IsBuyerMarketMaker = isBuyerMarketMaker;
    }

    public long AggregateTradeId { get; }

    public decimal Price { get; }

    public decimal Quantity { get; }

    public long FirstTradeId { get; }

    public long LastTradeId { get; }

    public Instant TradeTimeUtc { get; }

    public bool IsBuyerMarketMaker { get; }

    public static AggregateTradeEvent Create(
        Symbol symbol, Instant eventTimeUtc, long aggregateTradeId, decimal price, decimal quantity,
        long firstTradeId, long lastTradeId, Instant tradeTimeUtc, bool isBuyerMarketMaker)
    {
        Guard.AgainstNegativeOrZero(price, nameof(price));
        Guard.AgainstNegativeOrZero(quantity, nameof(quantity));

        if (lastTradeId < firstTradeId)
        {
            throw new ArgumentException(
                $"lastTradeId ({lastTradeId}) must not be less than firstTradeId ({firstTradeId}).", nameof(lastTradeId));
        }

        return new AggregateTradeEvent(symbol, eventTimeUtc, aggregateTradeId, price, quantity, firstTradeId, lastTradeId, tradeTimeUtc, isBuyerMarketMaker);
    }
}
