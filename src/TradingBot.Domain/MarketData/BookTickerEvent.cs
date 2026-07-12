using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.MarketData;

/// <summary>The best bid/ask update from Binance's <c>&lt;symbol&gt;@bookTicker</c> stream. This
/// stream carries no event-time field on the wire (unlike every other stream this platform
/// consumes); <see cref="MarketDataEvent.EventTimeUtc"/> is the local receive time instead.</summary>
public sealed record BookTickerEvent : MarketDataEvent
{
    private BookTickerEvent(Symbol symbol, Instant eventTimeUtc, long updateId, decimal bestBidPrice, decimal bestBidQuantity, decimal bestAskPrice, decimal bestAskQuantity)
        : base(symbol, eventTimeUtc)
    {
        UpdateId = updateId;
        BestBidPrice = bestBidPrice;
        BestBidQuantity = bestBidQuantity;
        BestAskPrice = bestAskPrice;
        BestAskQuantity = bestAskQuantity;
    }

    public long UpdateId { get; }

    public decimal BestBidPrice { get; }

    public decimal BestBidQuantity { get; }

    public decimal BestAskPrice { get; }

    public decimal BestAskQuantity { get; }

    public static BookTickerEvent Create(
        Symbol symbol, Instant eventTimeUtc, long updateId, decimal bestBidPrice, decimal bestBidQuantity, decimal bestAskPrice, decimal bestAskQuantity)
    {
        Guard.AgainstNegativeOrZero(bestBidPrice, nameof(bestBidPrice));
        Guard.AgainstNegative(bestBidQuantity, nameof(bestBidQuantity));
        Guard.AgainstNegativeOrZero(bestAskPrice, nameof(bestAskPrice));
        Guard.AgainstNegative(bestAskQuantity, nameof(bestAskQuantity));

        return new BookTickerEvent(symbol, eventTimeUtc, updateId, bestBidPrice, bestBidQuantity, bestAskPrice, bestAskQuantity);
    }
}
