using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Domain.Exchange;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>Mapping-focused tests against a scripted response (not the real API) — these assert
/// specific edge cases the live exchangeInfo payload won't reliably exercise on every test run,
/// notably the real anomaly <see cref="BinanceExchangeInfoClientTests"/> uncovered: at least one
/// live Binance symbol entry has a non-alphanumeric name that doesn't fit this platform's
/// <c>Symbol</c> value object.</summary>
public sealed class BinanceExchangeInfoClientMappingTests
{
    private const string ExchangeInfoTemplate = """
        {
          "timezone": "UTC",
          "serverTime": 1700000000000,
          "rateLimits": [
            {"rateLimitType": "REQUEST_WEIGHT", "interval": "MINUTE", "intervalNum": 1, "limit": 1200}
          ],
          "symbols": [__SYMBOLS__]
        }
        """;

    private const string ValidSymbol = """
        {
          "symbol": "BTCUSDT",
          "status": "TRADING",
          "baseAsset": "BTC",
          "baseAssetPrecision": 8,
          "quoteAsset": "USDT",
          "quoteAssetPrecision": 2,
          "isSpotTradingAllowed": true,
          "filters": [
            {"filterType": "PRICE_FILTER", "minPrice": "0.01", "maxPrice": "1000000.00", "tickSize": "0.01"},
            {"filterType": "LOT_SIZE", "minQty": "0.00001", "maxQty": "9000.00000000", "stepSize": "0.00001"},
            {"filterType": "NOTIONAL", "minNotional": "5.00000000", "applyMinToMarket": true, "maxNotional": "9000000.00000000", "applyMaxToMarket": false}
          ]
        }
        """;

    private const string MalformedSymbol = """
        {
          "symbol": "币安人生USDT",
          "status": "TRADING",
          "baseAsset": "币安人生",
          "baseAssetPrecision": 8,
          "quoteAsset": "USDT",
          "quoteAssetPrecision": 2,
          "isSpotTradingAllowed": false,
          "filters": []
        }
        """;

    private const string LegacyMinNotionalSymbol = """
        {
          "symbol": "ETHBTC",
          "status": "BREAK",
          "baseAsset": "ETH",
          "baseAssetPrecision": 8,
          "quoteAsset": "BTC",
          "quoteAssetPrecision": 8,
          "isSpotTradingAllowed": true,
          "filters": [
            {"filterType": "MIN_NOTIONAL", "minNotional": "0.0001", "applyToMarket": true, "avgPriceMins": 5}
          ]
        }
        """;

    private static BinanceExchangeInfoClient CreateSut(string symbolsJson)
    {
        string body = ExchangeInfoTemplate.Replace("__SYMBOLS__", symbolsJson);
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
            httpClient, TimeProvider.System, new Application.Exchange.RateLimitUsageTracker(),
            NullLogger<ResilientHttpRequestExecutor>.Instance, BinanceRestClientOptions.Default);
        return new BinanceExchangeInfoClient(executor, BinanceRestClientOptions.Default, NullLogger<BinanceExchangeInfoClient>.Instance);
    }

    [Fact]
    public async Task GetExchangeInfoAsync_SkipsAMalformedSymbolButKeepsTheRest()
    {
        BinanceExchangeInfoClient sut = CreateSut($"{ValidSymbol},{MalformedSymbol}");

        ExchangeInformation info = await sut.GetExchangeInfoAsync(CancellationToken.None);

        info.Symbols.Should().ContainSingle();
        info.Symbols[0].Symbol.Value.Should().Be("BTCUSDT");
    }

    [Fact]
    public async Task GetExchangeInfoAsync_WithOnlyAMalformedSymbol_ReturnsAnEmptySymbolListRatherThanThrowing()
    {
        BinanceExchangeInfoClient sut = CreateSut(MalformedSymbol);

        ExchangeInformation info = await sut.GetExchangeInfoAsync(CancellationToken.None);

        info.Symbols.Should().BeEmpty();
    }

    [Fact]
    public async Task GetExchangeInfoAsync_ParsesTheValidSymbolsFiltersCorrectly()
    {
        BinanceExchangeInfoClient sut = CreateSut(ValidSymbol);

        ExchangeInformation info = await sut.GetExchangeInfoAsync(CancellationToken.None);
        ExchangeSymbolInfo symbol = info.Symbols.Should().ContainSingle().Subject;

        symbol.PriceFilter!.TickSize.Should().Be(0.01m);
        symbol.LotSizeFilter!.StepSize.Should().Be(0.00001m);
        symbol.NotionalFilter!.MinNotional.Should().Be(5.00000000m);
        symbol.NotionalFilter!.MaxNotional.Should().Be(9000000.00000000m);
    }

    [Fact]
    public async Task GetExchangeInfoAsync_FallsBackToLegacyMinNotionalWhenNotionalFilterAbsent()
    {
        BinanceExchangeInfoClient sut = CreateSut(LegacyMinNotionalSymbol);

        ExchangeInformation info = await sut.GetExchangeInfoAsync(CancellationToken.None);
        ExchangeSymbolInfo symbol = info.Symbols.Should().ContainSingle().Subject;

        symbol.NotionalFilter!.MinNotional.Should().Be(0.0001m);
        symbol.NotionalFilter!.ApplyMinToMarket.Should().BeTrue();
        symbol.Status.IsTradable.Should().BeFalse();
    }
}
