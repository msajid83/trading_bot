using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.MarketData;

/// <summary>One individual trade from Binance's <c>&lt;symbol&gt;@trade</c> stream.</summary>
public sealed record TradeEvent : MarketDataEvent
{
    private TradeEvent(Symbol symbol, Instant eventTimeUtc, long tradeId, decimal price, decimal quantity, Instant tradeTimeUtc, bool isBuyerMarketMaker)
        : base(symbol, eventTimeUtc)
    {
        TradeId = tradeId;
        Price = price;
        Quantity = quantity;
        TradeTimeUtc = tradeTimeUtc;
        IsBuyerMarketMaker = isBuyerMarketMaker;
    }

    public long TradeId { get; }

    public decimal Price { get; }

    public decimal Quantity { get; }

    public Instant TradeTimeUtc { get; }

    /// <summary>Binance's "is the buyer the market maker" flag — when true, the trade was
    /// initiated by a sell order hitting a resting buy order (a "sell-side aggressor" trade).</summary>
    public bool IsBuyerMarketMaker { get; }

    public static TradeEvent Create(
        Symbol symbol, Instant eventTimeUtc, long tradeId, decimal price, decimal quantity, Instant tradeTimeUtc, bool isBuyerMarketMaker)
    {
        Guard.AgainstNegativeOrZero(price, nameof(price));
        Guard.AgainstNegativeOrZero(quantity, nameof(quantity));

        return new TradeEvent(symbol, eventTimeUtc, tradeId, price, quantity, tradeTimeUtc, isBuyerMarketMaker);
    }
}
