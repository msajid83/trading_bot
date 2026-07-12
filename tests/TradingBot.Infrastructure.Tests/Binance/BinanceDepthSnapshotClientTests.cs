using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Application.MarketData;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.ValueObjects;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>Integration tests against the real public Binance <c>GET /api/v3/depth</c> endpoint —
/// see <see cref="BinanceExchangeTimeClientTests"/> for why this uses the real API rather than a
/// fixture.</summary>
public sealed class BinanceDepthSnapshotClientTests
{
    private static BinanceDepthSnapshotClient CreateSut()
    {
        var httpClient = new HttpClient();
        var executor = new ResilientHttpRequestExecutor(
            httpClient, TimeProvider.System, new Application.Exchange.RateLimitUsageTracker(),
            NullLogger<ResilientHttpRequestExecutor>.Instance, BinanceRestClientOptions.Default);
        return new BinanceDepthSnapshotClient(executor, BinanceRestClientOptions.Default, TimeProvider.System);
    }

    [Fact]
    public async Task GetSnapshotAsync_ReturnsBidsAndAsksInPriceOrder()
    {
        var sut = CreateSut();

        OrderBookSnapshot snapshot = await sut.GetSnapshotAsync(Symbol.Create("BTCUSDT"), CancellationToken.None);

        snapshot.Bids.Should().NotBeEmpty();
        snapshot.Asks.Should().NotBeEmpty();
        snapshot.Bids.Select(b => b.Price).Should().BeInDescendingOrder();
        snapshot.Asks.Select(a => a.Price).Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task GetSnapshotAsync_TopBidIsBelowTopAsk()
    {
        var sut = CreateSut();

        OrderBookSnapshot snapshot = await sut.GetSnapshotAsync(Symbol.Create("BTCUSDT"), CancellationToken.None);

        snapshot.Bids[0].Price.Should().BeLessThan(snapshot.Asks[0].Price);
    }

    [Fact]
    public async Task GetSnapshotAsync_CanSeedARealOrderBook()
    {
        var sut = CreateSut();

        OrderBookSnapshot snapshot = await sut.GetSnapshotAsync(Symbol.Create("BTCUSDT"), CancellationToken.None);
        OrderBook book = OrderBook.FromSnapshot(snapshot);

        book.LastUpdateId.Should().Be(snapshot.LastUpdateId);
        book.BestBid.Should().NotBeNull();
        book.BestAsk.Should().NotBeNull();
    }
}
