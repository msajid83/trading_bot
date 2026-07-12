using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.MarketData;

/// <summary>
/// Thrown by <see cref="OrderBook.ApplyDiff"/> when a diff event's <c>U</c> (first update ID)
/// leaves a gap after the book's current <c>lastUpdateId</c> — meaning one or more updates were
/// missed (a dropped WebSocket message, a reconnect, a slow consumer). A locally maintained order
/// book with a gap in it is stale/conflicting data by definition; per the master prompt's
/// non-negotiable safety rules this must fail closed rather than silently continue on a
/// potentially wrong book. The caller (an <c>OrderBookSynchronizer</c>) reacts by discarding this
/// book and re-synchronizing from a fresh REST snapshot.
/// </summary>
public sealed class OrderBookGapDetectedException : DomainException
{
    public OrderBookGapDetectedException(Symbol symbol, long lastUpdateId, long nextEventFirstUpdateId)
        : base($"Order book gap detected for {symbol}: last applied update ID {lastUpdateId}, " +
               $"but next event starts at {nextEventFirstUpdateId} (expected {lastUpdateId + 1}).")
    {
        Symbol = symbol;
        LastUpdateId = lastUpdateId;
        NextEventFirstUpdateId = nextEventFirstUpdateId;
    }

    public Symbol Symbol { get; }

    public long LastUpdateId { get; }

    public long NextEventFirstUpdateId { get; }
}
