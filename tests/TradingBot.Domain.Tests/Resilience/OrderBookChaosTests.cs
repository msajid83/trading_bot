using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Resilience;

/// <summary>Chaos-style coverage for <see cref="OrderBook"/> beyond
/// <c>MarketData.OrderBookTests</c>'s single-diff-at-a-time cases: replay storms (the same diff
/// redelivered many times, as Binance's own docs say can happen around a reconnect), a gap
/// followed by the documented recovery (re-synchronize from a fresh snapshot), and scrambled
/// arrival order surviving via the documented "buffer during snapshot fetch, replay everything"
/// procedure.</summary>
public sealed class OrderBookChaosTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static OrderBookSnapshot Snapshot(long lastUpdateId) => OrderBookSnapshot.Create(
        BtcUsdt, lastUpdateId, [OrderBookLevel.Create(49999m, 1m)], [OrderBookLevel.Create(50001m, 1m)], Now());

    private static DepthUpdateEvent Diff(long firstUpdateId, long finalUpdateId, IReadOnlyList<OrderBookLevel>? bids = null) =>
        DepthUpdateEvent.Create(BtcUsdt, Now(), firstUpdateId, finalUpdateId, bids ?? [], []);

    // ---- Normal: network-loss-then-resync recovery flow ----

    [Fact]
    public void GapDetected_ResyncFromAFreshSnapshot_RecoversCleanly()
    {
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));
        book.ApplyDiff(Diff(1001, 1001, bids: [OrderBookLevel.Create(49999m, 5m)]));

        // Simulated network loss: several diffs never arrive, the next one received leaves a gap.
        Action act = () => book.ApplyDiff(Diff(1050, 1055));
        act.Should().Throw<OrderBookGapDetectedException>();
        book.LastUpdateId.Should().Be(1001, "a failed apply must never partially mutate the book");

        // The documented recovery: fetch a brand-new REST snapshot and rebuild from it.
        OrderBook recovered = OrderBook.FromSnapshot(Snapshot(1055));
        recovered.ApplyDiff(Diff(1056, 1056, bids: [OrderBookLevel.Create(49998m, 3m)]));

        recovered.LastUpdateId.Should().Be(1056);
        recovered.Bids.Should().Contain(l => l.Price == 49998m && l.Quantity == 3m);
    }

    // ---- Duplicate/redelivery storm ----

    [Fact]
    public void ApplyDiff_SameDiffRedeliveredManyTimes_IsIdempotentAfterTheFirstApplication()
    {
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));
        DepthUpdateEvent diff = Diff(1001, 1001, bids: [OrderBookLevel.Create(49999m, 7m)]);

        for (int i = 0; i < 50; i++)
        {
            book.ApplyDiff(diff);
        }

        book.LastUpdateId.Should().Be(1001);
        book.Bids.Should().ContainSingle(l => l.Price == 49999m && l.Quantity == 7m);
    }

    [Fact]
    public void ApplyDiff_LongRunOfRedeliveredStaleDiffsInterleavedWithNewOnes_OnlyAppliesEachOnce()
    {
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));
        DepthUpdateEvent first = Diff(1001, 1001, bids: [OrderBookLevel.Create(49999m, 1m)]);
        DepthUpdateEvent second = Diff(1002, 1002, bids: [OrderBookLevel.Create(49999m, 2m)]);

        // A burst of retransmissions of "first" arrives interleaved with the genuinely next diff —
        // every replay after the first genuine application must be a safe no-op.
        book.ApplyDiff(first);
        book.ApplyDiff(first);
        book.ApplyDiff(second);
        book.ApplyDiff(first);
        book.ApplyDiff(second);

        book.LastUpdateId.Should().Be(1002);
        book.Bids.Should().ContainSingle(l => l.Price == 49999m).Which.Quantity.Should().Be(2m);
    }

    // ---- Out-of-order arrival, recovered via the documented buffer-and-replay procedure ----

    [Fact]
    public void ScrambledArrivalOrder_BufferedThenReplayedInSequence_ProducesTheSameStateAsInOrderArrival()
    {
        OrderBookSnapshot snapshot = Snapshot(1000);
        DepthUpdateEvent[] inOrder =
        [
            Diff(1001, 1001, bids: [OrderBookLevel.Create(49999m, 1m)]),
            Diff(1002, 1002, bids: [OrderBookLevel.Create(49998m, 2m)]),
            Diff(1003, 1003, bids: [OrderBookLevel.Create(49997m, 3m)]),
        ];

        OrderBook expected = OrderBook.FromSnapshot(snapshot);
        foreach (DepthUpdateEvent diff in inOrder)
        {
            expected.ApplyDiff(diff);
        }

        // The network delivered them scrambled; a caller that buffers everything received while
        // fetching the snapshot and replays it afterward (Binance's documented procedure) must
        // reach identical state regardless of arrival order, because stale/gapped entries are
        // sorted out during replay by re-attempting the ones that gap until they connect.
        DepthUpdateEvent[] scrambled = [inOrder[2], inOrder[0], inOrder[1]];
        OrderBook recovered = OrderBook.FromSnapshot(snapshot);
        var pending = new Queue<DepthUpdateEvent>(scrambled);
        int guardIterations = 0;

        while (pending.Count > 0 && guardIterations++ < 100)
        {
            DepthUpdateEvent next = pending.Dequeue();
            try
            {
                recovered.ApplyDiff(next);
            }
            catch (OrderBookGapDetectedException)
            {
                pending.Enqueue(next);
            }
        }

        recovered.LastUpdateId.Should().Be(expected.LastUpdateId);
        recovered.Bids.Should().BeEquivalentTo(expected.Bids);
    }

    // ---- Soak: a long run of sequential diffs never leaks or corrupts state ----

    [Fact]
    public void ApplyDiff_LongSequentialRun_StaysConsistentAndBounded()
    {
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));

        for (int i = 1; i <= 5000; i++)
        {
            // Alternate add/remove at the same handful of price levels so the book's size stays
            // bounded even under a long run — a genuine memory-soak assertion, not just "doesn't
            // throw".
            decimal price = 49999m - (i % 10);
            decimal quantity = i % 3 == 0 ? 0m : i % 100;
            book.ApplyDiff(Diff(1000 + i, 1000 + i, bids: [OrderBookLevel.Create(price, quantity)]));
        }

        book.LastUpdateId.Should().Be(6000);
        book.Bids.Count.Should().BeLessThanOrEqualTo(11, "only the ~10 alternating price levels plus the original snapshot level should ever exist");
    }
}
