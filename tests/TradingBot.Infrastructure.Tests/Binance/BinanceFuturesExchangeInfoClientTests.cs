using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Application.Exchange;
using TradingBot.Domain.Futures;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>Tests <see cref="BinanceFuturesExchangeInfoClient"/> against a scripted
/// <see cref="FakeHttpMessageHandler"/> — a public, unsigned endpoint, so no vault/credential
/// setup is needed, unlike the signed account client.</summary>
public sealed class BinanceFuturesExchangeInfoClientTests
{
    private static BinanceFuturesExchangeInfoClient CreateSut(Func<HttpRequestMessage, int, HttpResponseMessage> responder)
    {
        var handler = new FakeHttpMessageHandler(responder);
        var httpClient = new HttpClient(handler);
        var executor = new ResilientHttpRequestExecutor(
            httpClient, TimeProvider.System, new RateLimitUsageTracker(), NullLogger<ResilientHttpRequestExecutor>.Instance,
            BinanceRestClientOptions.FuturesTestnet);

        return new BinanceFuturesExchangeInfoClient(executor, BinanceRestClientOptions.FuturesTestnet, NullLogger<BinanceFuturesExchangeInfoClient>.Instance);
    }

    private static HttpResponseMessage JsonResponse(string body)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return response;
    }

    private const string ExchangeInfoJson = """
        {
          "timezone": "UTC", "serverTime": 1700000000000, "rateLimits": [
            {"rateLimitType": "REQUEST_WEIGHT", "interval": "MINUTE", "intervalNum": 1, "limit": 2400}
          ],
          "symbols": [
            {
              "symbol": "BTCUSDT", "status": "TRADING", "baseAsset": "BTC", "quoteAsset": "USDT",
              "marginAsset": "USDT", "pricePrecision": 2, "quantityPrecision": 3,
              "filters": [
                {"filterType": "PRICE_FILTER", "minPrice": "0.10", "maxPrice": "1000000", "tickSize": "0.10"},
                {"filterType": "LOT_SIZE", "minQty": "0.001", "maxQty": "1000", "stepSize": "0.001"},
                {"filterType": "MARKET_LOT_SIZE", "minQty": "0.001", "maxQty": "100", "stepSize": "0.001"},
                {"filterType": "MIN_NOTIONAL", "notional": "5"}
              ]
            },
            { "symbol": "!@# INVALID", "status": "TRADING", "baseAsset": "X", "quoteAsset": "USDT", "marginAsset": "USDT",
              "pricePrecision": 2, "quantityPrecision": 3, "filters": [] }
          ]
        }
        """;

    [Fact]
    public async Task GetExchangeInfoAsync_ValidResponse_MapsSymbolAndFilters()
    {
        BinanceFuturesExchangeInfoClient client = CreateSut((_, _) => JsonResponse(ExchangeInfoJson));

        FuturesExchangeInformation info = await client.GetExchangeInfoAsync(CancellationToken.None);

        info.Symbols.Should().ContainSingle("the unmappable symbol must be skipped, not fail the whole response");
        FuturesSymbolInfo symbol = info.Symbols[0];
        symbol.MarginAsset.Should().Be(Domain.ValueObjects.Asset.Create("USDT"));
        symbol.PriceFilter.Should().NotBeNull();
        symbol.LotSizeFilter.Should().NotBeNull();
        symbol.MarketLotSizeFilter.Should().NotBeNull();
        symbol.MinNotionalFilter!.MinNotional.Should().Be(5m);
    }

    [Fact]
    public async Task GetExchangeInfoAsync_ValidResponse_MapsRateLimitsAndServerTime()
    {
        BinanceFuturesExchangeInfoClient client = CreateSut((_, _) => JsonResponse(ExchangeInfoJson));

        FuturesExchangeInformation info = await client.GetExchangeInfoAsync(CancellationToken.None);

        info.RateLimits.Should().ContainSingle();
        info.ServerTimeUtc.Value.Should().Be(DateTimeOffset.FromUnixTimeMilliseconds(1700000000000));
    }

    [Fact]
    public async Task GetExchangeInfoAsync_RequestsFuturesExchangeInfoPath()
    {
        HttpRequestMessage? captured = null;
        BinanceFuturesExchangeInfoClient client = CreateSut((request, _) =>
        {
            captured = request;
            return JsonResponse(ExchangeInfoJson);
        });

        await client.GetExchangeInfoAsync(CancellationToken.None);

        captured!.RequestUri!.AbsolutePath.Should().Be("/fapi/v1/exchangeInfo");
    }
}
