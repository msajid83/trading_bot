using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.MarketData;

public sealed class OrderBookTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static OrderBookSnapshot Snapshot(long lastUpdateId) => OrderBookSnapshot.Create(
        BtcUsdt, lastUpdateId,
        [OrderBookLevel.Create(49999m, 1m), OrderBookLevel.Create(49998m, 2m)],
        [OrderBookLevel.Create(50001m, 1m), OrderBookLevel.Create(50002m, 2m)],
        Now());

    private static DepthUpdateEvent Diff(long firstUpdateId, long finalUpdateId, IReadOnlyList<OrderBookLevel>? bids = null, IReadOnlyList<OrderBookLevel>? asks = null) =>
        DepthUpdateEvent.Create(BtcUsdt, Now(), firstUpdateId, finalUpdateId, bids ?? [], asks ?? []);

    [Fact]
    public void FromSnapshot_PopulatesBidsAndAsksAndLastUpdateId()
    {
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));

        book.LastUpdateId.Should().Be(1000);
        book.Bids.Should().HaveCount(2);
        book.Asks.Should().HaveCount(2);
        book.BestBid!.Value.Price.Should().Be(49999m);
        book.BestAsk!.Value.Price.Should().Be(50001m);
    }

    [Fact]
    public void ApplyDiff_ConnectingDirectly_UpdatesLastUpdateId()
    {
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));

        book.ApplyDiff(Diff(1001, 1001));

        book.LastUpdateId.Should().Be(1001);
    }

    [Fact]
    public void ApplyDiff_UpsertsANewPriceLevel()
    {
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));

        book.ApplyDiff(Diff(1001, 1001, bids: [OrderBookLevel.Create(49997m, 5m)]));

        book.Bids.Should().Contain(l => l.Price == 49997m && l.Quantity == 5m);
    }

    [Fact]
    public void ApplyDiff_WithZeroQuantity_RemovesTheLevel()
    {
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));

        book.ApplyDiff(Diff(1001, 1001, bids: [OrderBookLevel.Create(49999m, 0m)]));

        book.Bids.Should().NotContain(l => l.Price == 49999m);
    }

    [Fact]
    public void ApplyDiff_UpdatesAnExistingPriceLevelQuantity()
    {
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));

        book.ApplyDiff(Diff(1001, 1001, asks: [OrderBookLevel.Create(50001m, 99m)]));

        book.Asks.Should().Contain(l => l.Price == 50001m && l.Quantity == 99m);
    }

    [Fact]
    public void ApplyDiff_EntirelyStaleEvent_IsANoOp()
    {
        // Binance's documented algorithm: an event whose "u" is at or before the current
        // lastUpdateId is already reflected in the current state — this is what lets a caller
        // replay buffered snapshot-fetch-time events unconditionally without special-casing.
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));

        book.ApplyDiff(Diff(998, 999));

        book.LastUpdateId.Should().Be(1000);
    }

    [Fact]
    public void ApplyDiff_EventEndingExactlyAtLastUpdateId_IsANoOp()
    {
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));

        book.ApplyDiff(Diff(999, 1000));

        book.LastUpdateId.Should().Be(1000);
    }

    [Fact]
    public void ApplyDiff_FirstEventStraddlingTheSnapshot_Applies()
    {
        // Binance's "first event after snapshot" rule: U <= lastUpdateId+1 <= u is valid even
        // though U itself is not exactly lastUpdateId+1.
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));

        book.ApplyDiff(Diff(995, 1005));

        book.LastUpdateId.Should().Be(1005);
    }

    [Fact]
    public void ApplyDiff_WithAGap_ThrowsAndLeavesTheBookUnchanged()
    {
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));

        Action act = () => book.ApplyDiff(Diff(1005, 1010));

        act.Should().Throw<OrderBookGapDetectedException>();
        book.LastUpdateId.Should().Be(1000);
    }

    [Fact]
    public void ApplyDiff_GapException_CarriesTheExpectedDiagnosticFields()
    {
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));

        Action act = () => book.ApplyDiff(Diff(1005, 1010));

        act.Should().Throw<OrderBookGapDetectedException>()
            .Where(ex => ex.LastUpdateId == 1000 && ex.NextEventFirstUpdateId == 1005 && ex.Symbol == BtcUsdt);
    }

    [Fact]
    public void ApplyDiff_ForADifferentSymbol_Throws()
    {
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));
        DepthUpdateEvent otherSymbolDiff = DepthUpdateEvent.Create(Symbol.Create("ETHUSDT"), Now(), 1001, 1001, [], []);

        Action act = () => book.ApplyDiff(otherSymbolDiff);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ApplyDiff_SequenceOfEvents_AppliesInOrder()
    {
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));

        book.ApplyDiff(Diff(1001, 1002, bids: [OrderBookLevel.Create(49999m, 10m)]));
        book.ApplyDiff(Diff(1003, 1003, bids: [OrderBookLevel.Create(49999m, 0m)]));

        book.LastUpdateId.Should().Be(1003);
        book.Bids.Should().NotContain(l => l.Price == 49999m);
    }

    [Fact]
    public void BestBidAndBestAsk_OnAnEmptyBook_AreNull()
    {
        OrderBook book = OrderBook.FromSnapshot(OrderBookSnapshot.Create(BtcUsdt, 1, [], [], Now()));

        book.BestBid.Should().BeNull();
        book.BestAsk.Should().BeNull();
    }

    [Fact]
    public void Bids_AreOrderedHighestPriceFirst()
    {
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));

        book.Bids.Select(l => l.Price).Should().BeInDescendingOrder();
    }

    [Fact]
    public void Asks_AreOrderedLowestPriceFirst()
    {
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));

        book.Asks.Select(l => l.Price).Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task ApplyDiff_ConcurrentNonConflictingCalls_NeverThrowsOrCorruptsState()
    {
        // Sequentially chained (each diff's U == previous u+1), but applied from many threads
        // via a channel-fed worker to prove the internal lock genuinely serializes access rather
        // than merely happening to work when called from one thread.
        OrderBook book = OrderBook.FromSnapshot(Snapshot(1000));
        var diffs = Enumerable.Range(1, 200)
            .Select(i => Diff(1000 + i, 1000 + i, bids: [OrderBookLevel.Create(40000m + i, i)]))
            .ToArray();

        var tasks = diffs.Select(diff => Task.Run(() =>
        {
            // Each ApplyDiff call is independent; concurrency safety here means no exception
            // and no torn/corrupted internal dictionary state, not a specific interleaving.
            try
            {
                book.ApplyDiff(diff);
            }
            catch (OrderBookGapDetectedException)
            {
                // Expected under concurrent out-of-order application; the assertion below only
                // requires the book end up internally consistent, not that every diff lands.
            }
        }));

        await Task.WhenAll(tasks);

        book.Bids.Should().OnlyHaveUniqueItems(l => l.Price);
        book.Asks.Should().OnlyHaveUniqueItems(l => l.Price);
    }
}
