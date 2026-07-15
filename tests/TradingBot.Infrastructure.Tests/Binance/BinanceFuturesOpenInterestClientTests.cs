using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Application.Exchange;
using TradingBot.Domain.Futures;
using TradingBot.Domain.ValueObjects;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

public sealed class BinanceFuturesOpenInterestClientTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    private static BinanceFuturesOpenInterestClient CreateSut(Func<HttpRequestMessage, int, HttpResponseMessage> responder)
    {
        var handler = new FakeHttpMessageHandler(responder);
        var httpClient = new HttpClient(handler);
        var executor = new ResilientHttpRequestExecutor(
            httpClient, TimeProvider.System, new RateLimitUsageTracker(), NullLogger<ResilientHttpRequestExecutor>.Instance,
            BinanceRestClientOptions.FuturesTestnet);

        return new BinanceFuturesOpenInterestClient(executor, BinanceRestClientOptions.FuturesTestnet);
    }

    private static HttpResponseMessage JsonResponse(string body)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return response;
    }

    private const string OpenInterestJson = """{"symbol": "BTCUSDT", "openInterest": "12345.678", "time": 1700000000000}""";

    [Fact]
    public async Task GetOpenInterestAsync_ValidResponse_MapsFields()
    {
        BinanceFuturesOpenInterestClient client = CreateSut((_, _) => JsonResponse(OpenInterestJson));

        OpenInterestSample sample = await client.GetOpenInterestAsync(BtcUsdt, CancellationToken.None);

        sample.Symbol.Should().Be(BtcUsdt);
        sample.OpenInterestContracts.Should().Be(12345.678m);
    }

    [Fact]
    public async Task GetOpenInterestAsync_IncludesSymbolInQueryString()
    {
        HttpRequestMessage? captured = null;
        BinanceFuturesOpenInterestClient client = CreateSut((request, _) =>
        {
            captured = request;
            return JsonResponse(OpenInterestJson);
        });

        await client.GetOpenInterestAsync(BtcUsdt, CancellationToken.None);

        captured!.RequestUri!.Query.Should().Contain("symbol=BTCUSDT");
    }

    [Fact]
    public async Task GetOpenInterestAsync_NullDeserializedResponse_Throws()
    {
        BinanceFuturesOpenInterestClient client = CreateSut((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("null") };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            return response;
        });

        Func<Task> act = () => client.GetOpenInterestAsync(BtcUsdt, CancellationToken.None);

        await act.Should().ThrowAsync<ExchangeRequestException>();
    }
}
