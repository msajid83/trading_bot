using System.Runtime.CompilerServices;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.MarketData;

/// <summary>
/// Implements Binance's documented depth-stream synchronization procedure end to end: subscribe
/// to the diff stream, fetch a REST snapshot, discard/replay diffs against it, and detect gaps —
/// re-synchronizing from a fresh snapshot whenever one occurs (including transparently after the
/// underlying <see cref="IMarketDataStreamClient"/> reconnects, since a reconnect naturally
/// produces a sequence discontinuity that <see cref="OrderBook.ApplyDiff"/> already detects as a
/// gap; no separate "reconnected" signal is needed).
/// </summary>
public sealed class OrderBookSynchronizer(IMarketDataStreamClient streamClient, IDepthSnapshotClient snapshotClient)
{
    public async IAsyncEnumerable<OrderBook> SynchronizeAsync(Symbol symbol, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        StreamSubscription subscription = StreamSubscription.Create(symbol, MarketDataStreamKind.Depth);
        await using IAsyncEnumerator<MarketDataEvent> events = streamClient
            .SubscribeAsync([subscription], cancellationToken)
            .GetAsyncEnumerator(cancellationToken);

        while (true)
        {
            // Start pulling from the live stream before awaiting the snapshot, so any events
            // that arrive during the REST round-trip queue up in the client's own channel
            // instead of being missed — this is Binance's "buffer events while fetching the
            // snapshot" step, achieved for free by the channel's backpressure rather than a
            // second explicit buffer here.
            ValueTask<bool> hasNext = events.MoveNextAsync();

            OrderBookSnapshot snapshot = await snapshotClient.GetSnapshotAsync(symbol, cancellationToken).ConfigureAwait(false);
            OrderBook book = OrderBook.FromSnapshot(snapshot);
            yield return book;

            bool gapDetected = false;

            while (!gapDetected)
            {
                if (!await hasNext.ConfigureAwait(false))
                {
                    yield break;
                }

                if (events.Current is DepthUpdateEvent diff && diff.Symbol == symbol)
                {
                    // yield cannot appear inside a try/catch with a catch clause, so the apply
                    // step and the yield are deliberately separated.
                    bool applied = TryApplyDiff(book, diff, out gapDetected);

                    if (gapDetected)
                    {
                        break;
                    }

                    if (applied)
                    {
                        yield return book;
                    }
                }

                hasNext = events.MoveNextAsync();
            }
        }
    }

    private static bool TryApplyDiff(OrderBook book, DepthUpdateEvent diff, out bool gapDetected)
    {
        try
        {
            book.ApplyDiff(diff);
            gapDetected = false;
            return true;
        }
        catch (OrderBookGapDetectedException)
        {
            gapDetected = true;
            return false;
        }
    }
}
