using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Application.Exchange;
using TradingBot.Domain.Futures;
using TradingBot.Domain.ValueObjects;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

public sealed class BinanceFuturesFundingRateClientTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    private static BinanceFuturesFundingRateClient CreateSut(Func<HttpRequestMessage, int, HttpResponseMessage> responder)
    {
        var handler = new FakeHttpMessageHandler(responder);
        var httpClient = new HttpClient(handler);
        var executor = new ResilientHttpRequestExecutor(
            httpClient, TimeProvider.System, new RateLimitUsageTracker(), NullLogger<ResilientHttpRequestExecutor>.Instance,
            BinanceRestClientOptions.FuturesTestnet);

        return new BinanceFuturesFundingRateClient(executor, BinanceRestClientOptions.FuturesTestnet);
    }

    private static HttpResponseMessage JsonResponse(string body)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return response;
    }

    private const string FundingRateHistoryJson = """
        [
          {"symbol": "BTCUSDT", "fundingRate": "0.00010000", "fundingTime": 1699971200000},
          {"symbol": "BTCUSDT", "fundingRate": "-0.00050000", "fundingTime": 1700000000000}
        ]
        """;

    [Fact]
    public async Task GetFundingRateHistoryAsync_ValidResponse_MapsEventsInOrder()
    {
        BinanceFuturesFundingRateClient client = CreateSut((_, _) => JsonResponse(FundingRateHistoryJson));

        IReadOnlyList<FundingRateEvent> events = await client.GetFundingRateHistoryAsync(BtcUsdt, 2, CancellationToken.None);

        events.Should().HaveCount(2);
        events[0].FundingRate.Should().Be(0.0001m);
        events[1].FundingRate.Should().Be(-0.0005m);
    }

    [Fact]
    public async Task GetFundingRateHistoryAsync_EmptyResponse_ReturnsEmptyList()
    {
        BinanceFuturesFundingRateClient client = CreateSut((_, _) => JsonResponse("[]"));

        IReadOnlyList<FundingRateEvent> events = await client.GetFundingRateHistoryAsync(BtcUsdt, 10, CancellationToken.None);

        events.Should().BeEmpty();
    }

    [Fact]
    public async Task GetFundingRateHistoryAsync_ZeroLimit_Throws()
    {
        BinanceFuturesFundingRateClient client = CreateSut((_, _) => JsonResponse(FundingRateHistoryJson));

        Func<Task> act = () => client.GetFundingRateHistoryAsync(BtcUsdt, 0, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task GetFundingRateHistoryAsync_IncludesSymbolAndLimitInQueryString()
    {
        HttpRequestMessage? captured = null;
        BinanceFuturesFundingRateClient client = CreateSut((request, _) =>
        {
            captured = request;
            return JsonResponse(FundingRateHistoryJson);
        });

        await client.GetFundingRateHistoryAsync(BtcUsdt, 50, CancellationToken.None);

        captured!.RequestUri!.Query.Should().Contain("symbol=BTCUSDT").And.Contain("limit=50");
    }
}
