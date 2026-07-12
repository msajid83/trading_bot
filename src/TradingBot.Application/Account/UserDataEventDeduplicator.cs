using System.Runtime.CompilerServices;
using TradingBot.Domain.Account;

namespace TradingBot.Application.Account;

/// <summary>
/// Detects a user-data event Binance has already delivered once — the exchange's own
/// documentation notes the user-data stream can occasionally redeliver an event (most often
/// around a reconnect), so a consumer that isn't idempotent to that could double-count a fill or
/// re-apply a balance change. Deduplication is by full structural equality (the compiler-generated
/// equality every <c>record</c> type in the <see cref="UserDataEvent"/> hierarchy already has) —
/// two genuinely different real-world events colliding on every field (order ID, transaction
/// time, cumulative fill quantity, etc. included) is not realistically possible, so this needs no
/// exchange-specific sequence number the way <c>MarketData.OrderBook</c>'s gap detection does.
/// A bounded window (oldest entries evicted once <paramref name="capacity"/> is exceeded) keeps
/// memory flat for a long-running stream subscription.
/// </summary>
public sealed class UserDataEventDeduplicator(int capacity = 1000)
{
    private readonly Lock _lock = new();
    private readonly Queue<UserDataEvent> _insertionOrder = new();
    private readonly HashSet<UserDataEvent> _seen = [];

    /// <summary>Returns <see langword="true"/> if this exact event was already seen — the caller
    /// should skip processing it again.</summary>
    public bool IsDuplicate(UserDataEvent @event)
    {
        lock (_lock)
        {
            if (!_seen.Add(@event))
            {
                return true;
            }

            _insertionOrder.Enqueue(@event);

            if (_insertionOrder.Count > capacity)
            {
                UserDataEvent oldest = _insertionOrder.Dequeue();
                _seen.Remove(oldest);
            }

            return false;
        }
    }

    /// <summary>Convenience wrapper filtering an event stream down to first-occurrence-only.</summary>
    public async IAsyncEnumerable<UserDataEvent> DeduplicateAsync(
        IAsyncEnumerable<UserDataEvent> source, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (UserDataEvent @event in source.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            if (!IsDuplicate(@event))
            {
                yield return @event;
            }
        }
    }
}
