using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Application.Exchange;
using TradingBot.Domain.Futures;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>Tests <see cref="BinanceFuturesAccountClient"/> against a scripted
/// <see cref="FakeHttpMessageHandler"/> — like every other signed Binance client's tests in this
/// project, a real Futures Testnet API key/secret is needed to exercise the live API, which this
/// environment has no way to obtain safely (see ADR 0011), so this mocked coverage is the primary
/// verification of request construction and response mapping.</summary>
public sealed class BinanceFuturesAccountClientTests
{
    private static (BinanceFuturesAccountClient Client, List<HttpRequestMessage> CapturedRequests) CreateSut(
        Func<HttpRequestMessage, int, HttpResponseMessage> responder)
    {
        var captured = new List<HttpRequestMessage>();
        var handler = new FakeHttpMessageHandler((request, call) =>
        {
            captured.Add(request);
            return responder(request, call);
        });
        var httpClient = new HttpClient(handler);
        var executor = new ResilientHttpRequestExecutor(
            httpClient, TimeProvider.System, new RateLimitUsageTracker(), NullLogger<ResilientHttpRequestExecutor>.Instance,
            BinanceRestClientOptions.FuturesTestnet);

        var vault = new InMemorySecretVault();
        vault.StoreAsync(BinanceFuturesTestnetApiCredentialReader.ApiKeyVaultKey, Encoding.UTF8.GetBytes("test-futures-key"), CancellationToken.None).Wait();
        vault.StoreAsync(BinanceFuturesTestnetApiCredentialReader.ApiSecretVaultKey, Encoding.UTF8.GetBytes("test-futures-secret"), CancellationToken.None).Wait();

        var client = new BinanceFuturesAccountClient(executor, BinanceRestClientOptions.FuturesTestnet, vault, TimeProvider.System);
        return (client, captured);
    }

    private static HttpResponseMessage JsonResponse(string body)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return response;
    }

    private const string AccountJson = """
        {
          "canTrade": true, "totalWalletBalance": "10000.00000000", "totalMarginBalance": "10050.00000000",
          "totalUnrealizedProfit": "50.00000000", "totalMaintMargin": "25.00000000", "availableBalance": "9500.00000000",
          "updateTime": 1700000000000,
          "positions": [
            {
              "symbol": "BTCUSDT", "positionSide": "BOTH", "positionAmt": "0.500", "unrealizedProfit": "50.00000000",
              "isolated": true, "isolatedWallet": "2500.00000000", "entryPrice": "50000.0", "leverage": "10",
              "updateTime": 1700000000000
            },
            {
              "symbol": "ETHUSDT", "positionSide": "BOTH", "positionAmt": "0.000", "unrealizedProfit": "0.00000000",
              "isolated": false, "isolatedWallet": "0", "entryPrice": "0.0", "leverage": "20",
              "updateTime": 1700000000000
            }
          ]
        }
        """;

    // ---- GetAccountSnapshotAsync ----

    [Fact]
    public async Task GetAccountSnapshotAsync_ValidResponse_MapsAccountFields()
    {
        (BinanceFuturesAccountClient client, _) = CreateSut((_, _) => JsonResponse(AccountJson));

        FuturesAccountSnapshot snapshot = await client.GetAccountSnapshotAsync(CancellationToken.None);

        snapshot.CanTrade.Should().BeTrue();
        snapshot.TotalWalletBalance.Should().Be(10000.00m);
        snapshot.TotalUnrealizedProfit.Should().Be(50.00m);
        snapshot.Positions.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetAccountSnapshotAsync_IsolatedOpenPosition_MapsMarginTypeAndLeverage()
    {
        (BinanceFuturesAccountClient client, _) = CreateSut((_, _) => JsonResponse(AccountJson));

        FuturesAccountSnapshot snapshot = await client.GetAccountSnapshotAsync(CancellationToken.None);
        FuturesPosition btc = snapshot.Positions.Single(p => p.Symbol.Value == "BTCUSDT");

        btc.MarginType.Should().Be(MarginType.Isolated);
        btc.Leverage.Should().Be(10);
        btc.IsFlat.Should().BeFalse();
    }

    [Fact]
    public async Task GetAccountSnapshotAsync_CrossFlatPosition_MapsMarginTypeAndFlatState()
    {
        (BinanceFuturesAccountClient client, _) = CreateSut((_, _) => JsonResponse(AccountJson));

        FuturesAccountSnapshot snapshot = await client.GetAccountSnapshotAsync(CancellationToken.None);
        FuturesPosition eth = snapshot.Positions.Single(p => p.Symbol.Value == "ETHUSDT");

        eth.MarginType.Should().Be(MarginType.Cross);
        eth.IsFlat.Should().BeTrue();
    }

    [Fact]
    public async Task GetAccountSnapshotAsync_SignsRequestWithApiKeyHeader()
    {
        (BinanceFuturesAccountClient client, List<HttpRequestMessage> captured) = CreateSut((_, _) => JsonResponse(AccountJson));

        await client.GetAccountSnapshotAsync(CancellationToken.None);

        captured.Should().ContainSingle();
        captured[0].Headers.GetValues("X-MBX-APIKEY").Should().ContainSingle("test-futures-key");
        captured[0].RequestUri!.Query.Should().Contain("signature=");
    }

    // ---- GetPositionModeAsync ----

    [Fact]
    public async Task GetPositionModeAsync_DualSideFalse_ReturnsOneWay()
    {
        (BinanceFuturesAccountClient client, _) = CreateSut((_, _) => JsonResponse("""{"dualSidePosition": false}"""));

        PositionMode mode = await client.GetPositionModeAsync(CancellationToken.None);

        mode.Should().Be(PositionMode.OneWay);
    }

    [Fact]
    public async Task GetPositionModeAsync_DualSideTrue_ReturnsHedge()
    {
        (BinanceFuturesAccountClient client, _) = CreateSut((_, _) => JsonResponse("""{"dualSidePosition": true}"""));

        PositionMode mode = await client.GetPositionModeAsync(CancellationToken.None);

        mode.Should().Be(PositionMode.Hedge);
    }
}
