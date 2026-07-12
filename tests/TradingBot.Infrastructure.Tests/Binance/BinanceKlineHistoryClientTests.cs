using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Application.Exchange;
using TradingBot.Domain.Candles;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.ValueObjects;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>Integration tests against the real public Binance <c>klines</c> endpoint — see
/// <see cref="BinanceExchangeTimeClientTests"/> for why this uses the real API rather than a
/// fixture.</summary>
public sealed class BinanceKlineHistoryClientTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    private static BinanceKlineHistoryClient CreateSut()
    {
        var httpClient = new HttpClient();
        var executor = new ResilientHttpRequestExecutor(
            httpClient, TimeProvider.System, new RateLimitUsageTracker(),
            NullLogger<ResilientHttpRequestExecutor>.Instance, BinanceRestClientOptions.Default);
        return new BinanceKlineHistoryClient(executor, BinanceRestClientOptions.Default);
    }

    [Fact]
    public async Task GetHistoricalCandlesAsync_ReturnsTheRequestedNumberOfClosedCandles()
    {
        var sut = CreateSut();

        IReadOnlyList<Candle> candles = await sut.GetHistoricalCandlesAsync(BtcUsdt, KlineInterval.OneMinute, 10, CancellationToken.None);

        candles.Should().HaveCount(10);
        candles.Should().OnlyContain(c => c.Symbol == BtcUsdt && c.Interval == KlineInterval.OneMinute);
        candles.Should().OnlyContain(c => c.High >= c.Low && c.Volume >= 0m);
    }

    [Fact]
    public async Task GetHistoricalCandlesAsync_CandlesAreOrderedByOpenTimeAscending()
    {
        var sut = CreateSut();

        IReadOnlyList<Candle> candles = await sut.GetHistoricalCandlesAsync(BtcUsdt, KlineInterval.OneMinute, 10, CancellationToken.None);

        candles.Select(c => c.OpenTimeUtc.Value).Should().BeInAscendingOrder();
    }
}
