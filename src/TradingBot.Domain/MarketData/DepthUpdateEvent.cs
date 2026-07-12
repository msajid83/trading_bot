using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.MarketData;

/// <summary>One incremental order book update from Binance's
/// <c>&lt;symbol&gt;@depth</c> diff stream. <see cref="FirstUpdateId"/>/<see cref="FinalUpdateId"/>
/// (Binance's "U"/"u") are the sequence numbers <see cref="OrderBook.ApplyDiff"/> uses to detect
/// gaps and drive snapshot-recovery.</summary>
public sealed record DepthUpdateEvent : MarketDataEvent
{
    private DepthUpdateEvent(
        Symbol symbol, Instant eventTimeUtc, long firstUpdateId, long finalUpdateId,
        IReadOnlyList<OrderBookLevel> bids, IReadOnlyList<OrderBookLevel> asks)
        : base(symbol, eventTimeUtc)
    {
        FirstUpdateId = firstUpdateId;
        FinalUpdateId = finalUpdateId;
        Bids = bids;
        Asks = asks;
    }

    /// <summary>Binance's "U": the first update ID covered by this event.</summary>
    public long FirstUpdateId { get; }

    /// <summary>Binance's "u": the last update ID covered by this event.</summary>
    public long FinalUpdateId { get; }

    /// <summary>Changed bid levels; a zero quantity means "remove this level".</summary>
    public IReadOnlyList<OrderBookLevel> Bids { get; }

    /// <summary>Changed ask levels; a zero quantity means "remove this level".</summary>
    public IReadOnlyList<OrderBookLevel> Asks { get; }

    public static DepthUpdateEvent Create(
        Symbol symbol, Instant eventTimeUtc, long firstUpdateId, long finalUpdateId,
        IReadOnlyList<OrderBookLevel> bids, IReadOnlyList<OrderBookLevel> asks)
    {
        Guard.AgainstNull(bids, nameof(bids));
        Guard.AgainstNull(asks, nameof(asks));

        if (finalUpdateId < firstUpdateId)
        {
            throw new ArgumentException(
                $"finalUpdateId ({finalUpdateId}) must not be less than firstUpdateId ({firstUpdateId}).", nameof(finalUpdateId));
        }

        return new DepthUpdateEvent(symbol, eventTimeUtc, firstUpdateId, finalUpdateId, bids, asks);
    }
}
