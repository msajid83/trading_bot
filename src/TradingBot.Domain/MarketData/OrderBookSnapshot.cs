using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.MarketData;

/// <summary>A full order book snapshot from Binance's REST <c>GET /api/v3/depth</c> endpoint —
/// the starting point <see cref="OrderBook.FromSnapshot"/> reconciles against the diff stream,
/// per Binance's documented depth-stream synchronization procedure.</summary>
public sealed record OrderBookSnapshot
{
    private OrderBookSnapshot(Symbol symbol, long lastUpdateId, IReadOnlyList<OrderBookLevel> bids, IReadOnlyList<OrderBookLevel> asks, Instant capturedAtUtc)
    {
        Symbol = symbol;
        LastUpdateId = lastUpdateId;
        Bids = bids;
        Asks = asks;
        CapturedAtUtc = capturedAtUtc;
    }

    public Symbol Symbol { get; }

    public long LastUpdateId { get; }

    public IReadOnlyList<OrderBookLevel> Bids { get; }

    public IReadOnlyList<OrderBookLevel> Asks { get; }

    public Instant CapturedAtUtc { get; }

    public static OrderBookSnapshot Create(Symbol symbol, long lastUpdateId, IReadOnlyList<OrderBookLevel> bids, IReadOnlyList<OrderBookLevel> asks, Instant capturedAtUtc)
    {
        Guard.AgainstNull(bids, nameof(bids));
        Guard.AgainstNull(asks, nameof(asks));

        if (lastUpdateId < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lastUpdateId), lastUpdateId, "Value must not be negative.");
        }

        return new OrderBookSnapshot(symbol, lastUpdateId, bids, asks, capturedAtUtc);
    }
}
