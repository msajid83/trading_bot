using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Application.Exchange;
using TradingBot.Domain.Futures;
using TradingBot.Domain.ValueObjects;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

public sealed class BinanceFuturesMarkPriceClientTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    private static BinanceFuturesMarkPriceClient CreateSut(Func<HttpRequestMessage, int, HttpResponseMessage> responder)
    {
        var handler = new FakeHttpMessageHandler(responder);
        var httpClient = new HttpClient(handler);
        var executor = new ResilientHttpRequestExecutor(
            httpClient, TimeProvider.System, new RateLimitUsageTracker(), NullLogger<ResilientHttpRequestExecutor>.Instance,
            BinanceRestClientOptions.FuturesTestnet);

        return new BinanceFuturesMarkPriceClient(executor, BinanceRestClientOptions.FuturesTestnet);
    }

    private static HttpResponseMessage JsonResponse(string body)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return response;
    }

    private const string PremiumIndexJson = """
        {
          "symbol": "BTCUSDT", "markPrice": "50000.00", "indexPrice": "49995.50",
          "estimatedSettlePrice": "0", "lastFundingRate": "0.00010000",
          "nextFundingTime": 1700028800000, "time": 1700000000000
        }
        """;

    [Fact]
    public async Task GetMarkPriceAsync_ValidResponse_MapsFields()
    {
        BinanceFuturesMarkPriceClient client = CreateSut((_, _) => JsonResponse(PremiumIndexJson));

        MarkPriceSample sample = await client.GetMarkPriceAsync(BtcUsdt, CancellationToken.None);

        sample.MarkPrice.Should().Be(50000.00m);
        sample.IndexPrice.Should().Be(49995.50m);
        sample.LastFundingRate.Should().Be(0.0001m);
    }

    [Fact]
    public async Task GetMarkPriceAsync_NegativeLastFundingRate_MapsSuccessfully()
    {
        const string body = """
            {
              "symbol": "BTCUSDT", "markPrice": "50000.00", "indexPrice": "49995.50",
              "estimatedSettlePrice": "0", "lastFundingRate": "-0.00250000",
              "nextFundingTime": 1700028800000, "time": 1700000000000
            }
            """;
        BinanceFuturesMarkPriceClient client = CreateSut((_, _) => JsonResponse(body));

        MarkPriceSample sample = await client.GetMarkPriceAsync(BtcUsdt, CancellationToken.None);

        sample.LastFundingRate.Should().Be(-0.0025m);
    }

    [Fact]
    public async Task GetMarkPriceAsync_IncludesSymbolInQueryString()
    {
        HttpRequestMessage? captured = null;
        BinanceFuturesMarkPriceClient client = CreateSut((request, _) =>
        {
            captured = request;
            return JsonResponse(PremiumIndexJson);
        });

        await client.GetMarkPriceAsync(BtcUsdt, CancellationToken.None);

        captured!.RequestUri!.Query.Should().Contain("symbol=BTCUSDT");
    }
}
