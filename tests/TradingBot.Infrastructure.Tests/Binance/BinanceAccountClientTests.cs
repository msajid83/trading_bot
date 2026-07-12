using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Application.Account;
using TradingBot.Domain.Account;
using TradingBot.Domain.ValueObjects;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>
/// Tests <see cref="BinanceAccountClient"/> against a scripted <see cref="FakeHttpMessageHandler"/>
/// with realistic Binance JSON response shapes — private/signed endpoints need a real API
/// key/secret to exercise against the live API, which this environment has no way to obtain
/// safely (see ADR 0011), so this is the primary coverage for the DTO mapping and signed-request
/// construction.
/// </summary>
public sealed class BinanceAccountClientTests
{
    private static (BinanceAccountClient Client, InMemorySecretVault Vault, List<HttpRequestMessage> CapturedRequests) CreateSut(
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
            httpClient, TimeProvider.System, new Application.Exchange.RateLimitUsageTracker(),
            NullLogger<ResilientHttpRequestExecutor>.Instance, BinanceRestClientOptions.Default);

        var vault = new InMemorySecretVault();
        vault.StoreAsync(BinanceApiCredentialReader.ApiKeyVaultKey, Encoding.UTF8.GetBytes("test-api-key"), CancellationToken.None).Wait();
        vault.StoreAsync(BinanceApiCredentialReader.ApiSecretVaultKey, Encoding.UTF8.GetBytes("test-api-secret"), CancellationToken.None).Wait();

        var client = new BinanceAccountClient(executor, BinanceRestClientOptions.Default, vault, TimeProvider.System);
        return (client, vault, captured);
    }

    private static HttpResponseMessage JsonResponse(string body)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return response;
    }

    private const string AccountJson = """
        {
          "makerCommission": 15, "takerCommission": 15, "buyerCommission": 0, "sellerCommission": 0,
          "commissionRates": {"maker":"0.00150000","taker":"0.00150000","buyer":"0.00000000","seller":"0.00000000"},
          "canTrade": true, "canWithdraw": false, "canDeposit": true,
          "updateTime": 1499827319559,
          "accountType": "SPOT",
          "balances": [
            {"asset":"BTC","free":"4723846.89208129","locked":"0.00000000"},
            {"asset":"LTC","free":"4763368.68006011","locked":"0.00000000"}
          ],
          "permissions": ["SPOT"]
        }
        """;

    [Fact]
    public async Task GetAccountSnapshotAsync_MapsPermissionsBalancesAndCommission()
    {
        (BinanceAccountClient client, _, List<HttpRequestMessage> captured) = CreateSut((_, _) => JsonResponse(AccountJson));

        AccountSnapshot snapshot = await client.GetAccountSnapshotAsync(CancellationToken.None);

        snapshot.Permissions.CanTrade.Should().BeTrue();
        snapshot.Permissions.CanWithdraw.Should().BeFalse();
        snapshot.Balances.Should().Contain(b => b.Asset.Value == "BTC" && b.Free == 4723846.89208129m);
        snapshot.MakerCommissionRate.Should().Be(0.00150000m);
        captured.Should().ContainSingle();
    }

    [Fact]
    public async Task GetAccountSnapshotAsync_SignsTheRequestAndSetsTheApiKeyHeader()
    {
        (BinanceAccountClient client, _, List<HttpRequestMessage> captured) = CreateSut((_, _) => JsonResponse(AccountJson));

        await client.GetAccountSnapshotAsync(CancellationToken.None);

        HttpRequestMessage request = captured.Should().ContainSingle().Subject;
        request.Headers.Should().Contain(h => h.Key == "X-MBX-APIKEY" && h.Value.Contains("test-api-key"));
        string query = request.RequestUri!.Query;
        query.Should().Contain("timestamp=");
        query.Should().Contain("recvWindow=5000");
        query.Should().Contain("signature=");
        query.Should().NotContain("test-api-secret");
    }

    [Fact]
    public async Task GetAccountSnapshotAsync_WithNoCredentialsConfigured_ThrowsWithoutSendingARequest()
    {
        var handler = new FakeHttpMessageHandler((_, _) => throw new InvalidOperationException("should not be called"));
        var httpClient = new HttpClient(handler);
        var executor = new ResilientHttpRequestExecutor(
            httpClient, TimeProvider.System, new Application.Exchange.RateLimitUsageTracker(),
            NullLogger<ResilientHttpRequestExecutor>.Instance, BinanceRestClientOptions.Default);
        var client = new BinanceAccountClient(executor, BinanceRestClientOptions.Default, new InMemorySecretVault(), TimeProvider.System);

        Func<Task> act = () => client.GetAccountSnapshotAsync(CancellationToken.None);

        await act.Should().ThrowAsync<AccountCredentialsNotConfiguredException>();
    }

    private const string OrdersJson = """
        [
          {"symbol":"LTCBTC","orderId":1,"clientOrderId":"myOrder1","price":"0.1","origQty":"1.0",
           "executedQty":"0.5","status":"PARTIALLY_FILLED","timeInForce":"GTC","type":"LIMIT","side":"BUY",
           "time":1499827319559,"updateTime":1499827319560}
        ]
        """;

    [Fact]
    public async Task GetOpenOrdersAsync_WithSymbol_IncludesItInTheQuery()
    {
        (BinanceAccountClient client, _, List<HttpRequestMessage> captured) = CreateSut((_, _) => JsonResponse(OrdersJson));

        IReadOnlyList<OrderRecord> orders = await client.GetOpenOrdersAsync(Symbol.Create("LTCBTC"), CancellationToken.None);

        orders.Should().ContainSingle();
        orders[0].ExchangeOrderId.Should().Be(1);
        orders[0].ExecutedQuantity.Should().Be(0.5m);
        captured[0].RequestUri!.Query.Should().Contain("symbol=LTCBTC");
    }

    [Fact]
    public async Task GetOpenOrdersAsync_WithoutSymbol_OmitsItFromTheQuery()
    {
        (BinanceAccountClient client, _, List<HttpRequestMessage> captured) = CreateSut((_, _) => JsonResponse(OrdersJson));

        await client.GetOpenOrdersAsync(null, CancellationToken.None);

        captured[0].RequestUri!.Query.Should().NotContain("symbol=");
    }

    [Fact]
    public async Task GetOrderHistoryAsync_ReturnsMappedOrders()
    {
        (BinanceAccountClient client, _, _) = CreateSut((_, _) => JsonResponse(OrdersJson));

        IReadOnlyList<OrderRecord> orders = await client.GetOrderHistoryAsync(Symbol.Create("LTCBTC"), CancellationToken.None);

        orders.Should().ContainSingle().Which.Status.Should().Be(ExchangeOrderStatus.Create("PARTIALLY_FILLED"));
    }

    private const string TradesJson = """
        [
          {"symbol":"BNBBTC","id":28457,"orderId":100234,"price":"4.00000100","qty":"12.00000000",
           "quoteQty":"48.000012","commission":"10.10000000","commissionAsset":"BNB",
           "time":1499865549590,"isBuyer":true,"isMaker":false,"isBestMatch":true}
        ]
        """;

    [Fact]
    public async Task GetTradeHistoryAsync_ReturnsMappedTrades()
    {
        (BinanceAccountClient client, _, _) = CreateSut((_, _) => JsonResponse(TradesJson));

        IReadOnlyList<TradeRecord> trades = await client.GetTradeHistoryAsync(Symbol.Create("BNBBTC"), CancellationToken.None);

        TradeRecord trade = trades.Should().ContainSingle().Subject;
        trade.TradeId.Should().Be(28457);
        trade.Commission.Should().Be(10.10000000m);
        trade.CommissionAsset.Value.Should().Be("BNB");
        trade.IsBuyer.Should().BeTrue();
    }
}
