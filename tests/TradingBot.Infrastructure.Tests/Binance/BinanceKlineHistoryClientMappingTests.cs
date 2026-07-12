using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Application.Exchange;
using TradingBot.Domain.Candles;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.ValueObjects;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>Mapping-focused tests against a scripted kline response (not the real API) — proves
/// the positional array parsing (<c>[openTime, open, high, low, close, volume, closeTime,
/// quoteVolume, tradeCount, ...]</c>) is correct without depending on live market data.</summary>
public sealed class BinanceKlineHistoryClientMappingTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly KlineInterval OneMinute = KlineInterval.OneMinute;

    private const string OneKlineJson = """
        [
          [1700000000000,"100.00000000","110.00000000","90.00000000","105.00000000","10.50000000",1700000059999,"1050.00000000",25,"5.00000000","500.00000000","0"]
        ]
        """;

    private static BinanceKlineHistoryClient CreateSut(string body)
    {
        var handler = new FakeHttpMessageHandler((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body),
            };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            return response;
        });
        var httpClient = new HttpClient(handler);
        var executor = new ResilientHttpRequestExecutor(
            httpClient, TimeProvider.System, new RateLimitUsageTracker(),
            NullLogger<ResilientHttpRequestExecutor>.Instance, BinanceRestClientOptions.Default);
        return new BinanceKlineHistoryClient(executor, BinanceRestClientOptions.Default);
    }

    [Fact]
    public async Task GetHistoricalCandlesAsync_MapsAllFieldsPositionally()
    {
        BinanceKlineHistoryClient sut = CreateSut(OneKlineJson);

        IReadOnlyList<Candle> candles = await sut.GetHistoricalCandlesAsync(BtcUsdt, OneMinute, 1, CancellationToken.None);

        Candle candle = candles.Should().ContainSingle().Subject;
        candle.Symbol.Should().Be(BtcUsdt);
        candle.Interval.Should().Be(OneMinute);
        candle.OpenTimeUtc.Value.ToUnixTimeMilliseconds().Should().Be(1700000000000);
        candle.CloseTimeUtc.Value.ToUnixTimeMilliseconds().Should().Be(1700000059999);
        candle.Open.Should().Be(100.00000000m);
        candle.High.Should().Be(110.00000000m);
        candle.Low.Should().Be(90.00000000m);
        candle.Close.Should().Be(105.00000000m);
        candle.Volume.Should().Be(10.50000000m);
        candle.QuoteVolume.Should().Be(1050.00000000m);
        candle.TradeCount.Should().Be(25);
        candle.IsClosed.Should().BeTrue();
    }

    [Fact]
    public async Task GetHistoricalCandlesAsync_EmptyResponse_ReturnsAnEmptyList()
    {
        BinanceKlineHistoryClient sut = CreateSut("[]");

        IReadOnlyList<Candle> candles = await sut.GetHistoricalCandlesAsync(BtcUsdt, OneMinute, 1, CancellationToken.None);

        candles.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GetHistoricalCandlesAsync_WithNonPositiveLimit_Throws(int limit)
    {
        BinanceKlineHistoryClient sut = CreateSut(OneKlineJson);

        Func<Task> act = () => sut.GetHistoricalCandlesAsync(BtcUsdt, OneMinute, limit, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }
}
