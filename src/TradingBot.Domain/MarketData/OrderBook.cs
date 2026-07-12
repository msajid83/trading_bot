using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.MarketData;

/// <summary>
/// A locally maintained, continuously reconciled order book, built from a REST
/// <see cref="OrderBookSnapshot"/> and kept current by applying <see cref="DepthUpdateEvent"/>s
/// from the diff stream — Binance's documented depth-stream synchronization procedure:
/// <list type="number">
/// <item>Start from a snapshot's <c>lastUpdateId</c>.</item>
/// <item>Apply each subsequent diff whose <c>u</c> is greater than the current
/// <c>lastUpdateId</c> (an event entirely covered by the snapshot or an already-applied diff is a
/// safe no-op — this is what lets a caller "buffer" diffs received while fetching the snapshot
/// and simply replay all of them afterward without special-casing the first one).</item>
/// <item>Reject (<see cref="OrderBookGapDetectedException"/>) any diff whose <c>U</c> leaves a gap
/// after the current <c>lastUpdateId</c> — at least one update was missed and this book can no
/// longer be trusted; the caller must re-synchronize from a fresh snapshot.</item>
/// </list>
/// A per-instance lock protects concurrent reads (e.g. IPC/UI queries) from a concurrent
/// <see cref="ApplyDiff"/> call, the same pattern as <c>StateMachineEntity</c>'s transition lock.
/// </summary>
public sealed class OrderBook
{
    private readonly Lock _lock = new();
    private readonly SortedDictionary<decimal, decimal> _bids = new(Comparer<decimal>.Create((a, b) => b.CompareTo(a)));
    private readonly SortedDictionary<decimal, decimal> _asks = new();

    private OrderBook(Symbol symbol, long lastUpdateId)
    {
        Symbol = symbol;
        LastUpdateId = lastUpdateId;
    }

    public Symbol Symbol { get; }

    public long LastUpdateId { get; private set; }

    public static OrderBook FromSnapshot(OrderBookSnapshot snapshot)
    {
        Guard.AgainstNull(snapshot, nameof(snapshot));

        var book = new OrderBook(snapshot.Symbol, snapshot.LastUpdateId);

        foreach (OrderBookLevel level in snapshot.Bids)
        {
            book._bids[level.Price] = level.Quantity;
        }

        foreach (OrderBookLevel level in snapshot.Asks)
        {
            book._asks[level.Price] = level.Quantity;
        }

        return book;
    }

    /// <summary>Applies one diff event, or safely no-ops if it is entirely stale (already covered
    /// by the current state). Throws <see cref="OrderBookGapDetectedException"/> if the diff
    /// leaves a gap — the book is left unmodified in that case, so the caller can inspect it (or
    /// simply discard it) before re-synchronizing.</summary>
    public void ApplyDiff(DepthUpdateEvent diff)
    {
        Guard.AgainstNull(diff, nameof(diff));

        if (diff.Symbol != Symbol)
        {
            throw new ArgumentException(
                $"Diff is for symbol '{diff.Symbol}' but this order book is for '{Symbol}'.", nameof(diff));
        }

        lock (_lock)
        {
            if (diff.FinalUpdateId <= LastUpdateId)
            {
                // Entirely stale — already reflected in the current state (either by the
                // snapshot or a previously applied diff). Not an error: this is exactly what
                // lets a caller replay snapshot-fetch-time buffered events unconditionally.
                return;
            }

            if (diff.FirstUpdateId > LastUpdateId + 1)
            {
                throw new OrderBookGapDetectedException(Symbol, LastUpdateId, diff.FirstUpdateId);
            }

            ApplyLevels(_bids, diff.Bids);
            ApplyLevels(_asks, diff.Asks);
            LastUpdateId = diff.FinalUpdateId;
        }
    }

    public IReadOnlyList<OrderBookLevel> Bids
    {
        get
        {
            lock (_lock)
            {
                return [.. _bids.Select(kvp => OrderBookLevel.Create(kvp.Key, kvp.Value))];
            }
        }
    }

    public IReadOnlyList<OrderBookLevel> Asks
    {
        get
        {
            lock (_lock)
            {
                return [.. _asks.Select(kvp => OrderBookLevel.Create(kvp.Key, kvp.Value))];
            }
        }
    }

    public OrderBookLevel? BestBid
    {
        get
        {
            lock (_lock)
            {
                return _bids.Count == 0 ? null : OrderBookLevel.Create(_bids.First().Key, _bids.First().Value);
            }
        }
    }

    public OrderBookLevel? BestAsk
    {
        get
        {
            lock (_lock)
            {
                return _asks.Count == 0 ? null : OrderBookLevel.Create(_asks.First().Key, _asks.First().Value);
            }
        }
    }

    private static void ApplyLevels(SortedDictionary<decimal, decimal> side, IReadOnlyList<OrderBookLevel> levels)
    {
        foreach (OrderBookLevel level in levels)
        {
            if (level.Quantity == 0m)
            {
                side.Remove(level.Price);
            }
            else
            {
                side[level.Price] = level.Quantity;
            }
        }
    }
}
