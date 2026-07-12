using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Application.MarketData;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.ValueObjects;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>Integration tests against the real live public Binance WebSocket endpoint — see
/// <see cref="BinanceExchangeTimeClientTests"/> for why this project tests external connectivity
/// against the real service rather than a fixture. BTC/USDT is one of the most active pairs on
/// the exchange specifically so these don't need a long timeout to reliably observe an event.</summary>
public sealed class BinanceMarketDataWebSocketClientLiveTests
{
    private static BinanceMarketDataWebSocketClient CreateSut() =>
        new(TimeProvider.System, NullLogger<BinanceMarketDataWebSocketClient>.Instance, BinanceRestClientOptions.Default);

    [Fact]
    public async Task SubscribeAsync_ToTradeStream_ReceivesARealTrade()
    {
        BinanceMarketDataWebSocketClient sut = CreateSut();
        StreamSubscription subscription = StreamSubscription.Create(Symbol.Create("BTCUSDT"), MarketDataStreamKind.Trade);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        await foreach (MarketDataEvent evt in sut.SubscribeAsync([subscription], cts.Token))
        {
            TradeEvent trade = evt.Should().BeOfType<TradeEvent>().Subject;
            trade.Symbol.Value.Should().Be("BTCUSDT");
            trade.Price.Should().BeGreaterThan(0);
            return;
        }

        Assert.Fail("Did not receive a trade event within the timeout.");
    }

    [Fact]
    public async Task SubscribeAsync_ToBookTickerStream_ReceivesARealUpdate()
    {
        BinanceMarketDataWebSocketClient sut = CreateSut();
        StreamSubscription subscription = StreamSubscription.Create(Symbol.Create("BTCUSDT"), MarketDataStreamKind.BookTicker);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        await foreach (MarketDataEvent evt in sut.SubscribeAsync([subscription], cts.Token))
        {
            BookTickerEvent bookTicker = evt.Should().BeOfType<BookTickerEvent>().Subject;
            bookTicker.BestBidPrice.Should().BeLessThan(bookTicker.BestAskPrice);
            return;
        }

        Assert.Fail("Did not receive a bookTicker event within the timeout.");
    }

    [Fact]
    public async Task SubscribeAsync_ToMultipleCombinedStreams_ReceivesEventsForBoth()
    {
        BinanceMarketDataWebSocketClient sut = CreateSut();
        StreamSubscription[] subscriptions =
        [
            StreamSubscription.Create(Symbol.Create("BTCUSDT"), MarketDataStreamKind.Trade),
            StreamSubscription.Create(Symbol.Create("BTCUSDT"), MarketDataStreamKind.BookTicker),
        ];
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var kindsSeen = new HashSet<Type>();

        await foreach (MarketDataEvent evt in sut.SubscribeAsync(subscriptions, cts.Token))
        {
            kindsSeen.Add(evt.GetType());

            if (kindsSeen.Count == 2)
            {
                break;
            }
        }

        kindsSeen.Should().Contain([typeof(TradeEvent), typeof(BookTickerEvent)]);
    }

    [Fact]
    public async Task OrderBookSynchronizer_AgainstTheRealFeed_ProducesAValidBookAcrossSeveralUpdates()
    {
        // The real end-to-end proof of Binance's documented snapshot-recovery algorithm: a real
        // REST snapshot reconciled against real live diff-stream sequence numbers, staying
        // internally consistent (no gap exception surfacing as a test failure) across several
        // consecutive updates on an active pair.
        var streamClient = CreateSut();
        var httpClient = new HttpClient();
        var executor = new ResilientHttpRequestExecutor(
            httpClient, TimeProvider.System, new Application.Exchange.RateLimitUsageTracker(),
            NullLogger<ResilientHttpRequestExecutor>.Instance, BinanceRestClientOptions.Default);
        var snapshotClient = new BinanceDepthSnapshotClient(executor, BinanceRestClientOptions.Default, TimeProvider.System);
        var synchronizer = new OrderBookSynchronizer(streamClient, snapshotClient);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        int updatesObserved = 0;

        await foreach (OrderBook book in synchronizer.SynchronizeAsync(Symbol.Create("BTCUSDT"), cts.Token))
        {
            book.BestBid.Should().NotBeNull();
            book.BestAsk.Should().NotBeNull();
            book.BestBid!.Value.Price.Should().BeLessThan(book.BestAsk!.Value.Price);

            updatesObserved++;

            if (updatesObserved >= 5)
            {
                break;
            }
        }

        updatesObserved.Should().BeGreaterOrEqualTo(5);
    }
}
