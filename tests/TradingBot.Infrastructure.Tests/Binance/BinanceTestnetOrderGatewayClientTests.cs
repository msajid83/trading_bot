using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Application.Execution;
using TradingBot.Domain.Account;
using TradingBot.Domain.Orders;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>
/// Tests <see cref="BinanceTestnetOrderGatewayClient"/> against a scripted
/// <see cref="FakeHttpMessageHandler"/> — like every other signed Binance client's tests in this
/// project, a real Testnet API key/secret is needed to exercise the live API, which this
/// environment has no way to obtain safely (see ADR 0011), so this mocked coverage is the primary
/// verification of request construction and response mapping.
/// </summary>
public sealed class BinanceTestnetOrderGatewayClientTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly ClientOrderId TestClientOrderId = ClientOrderId.Create("test-order-1");

    private static (BinanceTestnetOrderGatewayClient Client, List<HttpRequestMessage> CapturedRequests) CreateSut(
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
            NullLogger<ResilientHttpRequestExecutor>.Instance, BinanceRestClientOptions.Testnet);

        var vault = new InMemorySecretVault();
        vault.StoreAsync(BinanceTestnetApiCredentialReader.ApiKeyVaultKey, Encoding.UTF8.GetBytes("test-testnet-key"), CancellationToken.None).Wait();
        vault.StoreAsync(BinanceTestnetApiCredentialReader.ApiSecretVaultKey, Encoding.UTF8.GetBytes("test-testnet-secret"), CancellationToken.None).Wait();

        var client = new BinanceTestnetOrderGatewayClient(executor, BinanceRestClientOptions.Testnet, vault, TimeProvider.System);
        return (client, captured);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string body)
    {
        var response = new HttpResponseMessage(statusCode) { Content = new StringContent(body) };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return response;
    }

    private const string FilledMarketOrderJson = """
        {
          "symbol": "BTCUSDT", "orderId": 123456, "clientOrderId": "test-order-1",
          "price": "0.00000000", "origQty": "0.01000000", "executedQty": "0.01000000",
          "status": "FILLED", "type": "MARKET", "side": "BUY", "transactTime": 1700000000000,
          "fills": [
            {"price": "50000.00000000", "qty": "0.00500000", "commission": "0.00000500", "commissionAsset": "BTC"},
            {"price": "50010.00000000", "qty": "0.00500000", "commission": "0.00000500", "commissionAsset": "BTC"}
          ]
        }
        """;

    private const string OpenLimitOrderJson = """
        {
          "symbol": "BTCUSDT", "orderId": 123457, "clientOrderId": "test-order-1",
          "price": "49000.00000000", "origQty": "0.01000000", "executedQty": "0.00000000",
          "status": "NEW", "type": "LIMIT", "side": "BUY", "transactTime": 1700000000000,
          "fills": []
        }
        """;

    private const string OrderDoesNotExistJson = """{"code":-2013,"msg":"Order does not exist."}""";

    private const string InsufficientBalanceJson = """{"code":-2010,"msg":"Account has insufficient balance for requested action."}""";

    // ---- PlaceOrderAsync ----

    [Fact]
    public async Task PlaceOrderAsync_MarketOrderFilled_MapsAckAndFills()
    {
        (BinanceTestnetOrderGatewayClient client, List<HttpRequestMessage> captured) =
            CreateSut((_, _) => JsonResponse(HttpStatusCode.OK, FilledMarketOrderJson));

        var request = new OrderPlacementRequest(
            BtcUsdt, TradeSide.Buy, OrderType.Market, TimeInForce.GoodTilCanceled, TestClientOrderId, Quantity.Create(0.01m), null);

        ExchangeOrderAck ack = await client.PlaceOrderAsync(request, CancellationToken.None);

        ack.ExchangeOrderId.Should().Be("123456");
        ack.Status.Should().Be(ExchangeOrderStatus.Filled);
        ack.Fills.Should().HaveCount(2);
        ack.Fills[0].Price.Value.Should().Be(50000.00000000m);
        ack.Fills.Sum(f => f.Quantity.Value).Should().Be(0.01m);
        captured.Should().ContainSingle();
        captured[0].RequestUri!.ToString().Should().Contain("testnet.binance.vision");
    }

    [Fact]
    public async Task PlaceOrderAsync_MarketOrder_DoesNotIncludeTimeInForceOrPrice()
    {
        (BinanceTestnetOrderGatewayClient client, List<HttpRequestMessage> captured) =
            CreateSut((_, _) => JsonResponse(HttpStatusCode.OK, FilledMarketOrderJson));

        var request = new OrderPlacementRequest(
            BtcUsdt, TradeSide.Buy, OrderType.Market, TimeInForce.GoodTilCanceled, TestClientOrderId, Quantity.Create(0.01m), null);

        await client.PlaceOrderAsync(request, CancellationToken.None);

        string query = captured[0].RequestUri!.Query;
        query.Should().NotContain("timeInForce");
        query.Should().NotContain("price=");
    }

    [Fact]
    public async Task PlaceOrderAsync_LimitOrder_IncludesTimeInForceAndPrice()
    {
        (BinanceTestnetOrderGatewayClient client, List<HttpRequestMessage> captured) =
            CreateSut((_, _) => JsonResponse(HttpStatusCode.OK, OpenLimitOrderJson));

        var request = new OrderPlacementRequest(
            BtcUsdt, TradeSide.Buy, OrderType.Limit, TimeInForce.ImmediateOrCancel, TestClientOrderId, Quantity.Create(0.01m), Price.Create(49000m));

        await client.PlaceOrderAsync(request, CancellationToken.None);

        string query = captured[0].RequestUri!.Query;
        query.Should().Contain("timeInForce=IOC");
        query.Should().Contain("price=49000");
        query.Should().Contain("type=LIMIT");
    }

    [Fact]
    public async Task PlaceOrderAsync_SignsTheRequestAndSetsApiKeyHeader()
    {
        (BinanceTestnetOrderGatewayClient client, List<HttpRequestMessage> captured) =
            CreateSut((_, _) => JsonResponse(HttpStatusCode.OK, FilledMarketOrderJson));

        var request = new OrderPlacementRequest(
            BtcUsdt, TradeSide.Buy, OrderType.Market, TimeInForce.GoodTilCanceled, TestClientOrderId, Quantity.Create(0.01m), null);

        await client.PlaceOrderAsync(request, CancellationToken.None);

        captured[0].Headers.GetValues("X-MBX-APIKEY").Should().ContainSingle("test-testnet-key");
        captured[0].RequestUri!.Query.Should().Contain("signature=");
    }

    [Fact]
    public async Task PlaceOrderAsync_ExchangeRejects_ThrowsOrderRejectedExceptionWithCode()
    {
        (BinanceTestnetOrderGatewayClient client, _) =
            CreateSut((_, _) => JsonResponse(HttpStatusCode.BadRequest, InsufficientBalanceJson));

        var request = new OrderPlacementRequest(
            BtcUsdt, TradeSide.Buy, OrderType.Market, TimeInForce.GoodTilCanceled, TestClientOrderId, Quantity.Create(100m), null);

        Func<Task> act = async () => await client.PlaceOrderAsync(request, CancellationToken.None);

        (await act.Should().ThrowAsync<OrderRejectedException>()).Which.ErrorCode.Should().Be(-2010);
    }

    // ---- TryGetOrderAsync ----

    [Fact]
    public async Task TryGetOrderAsync_OrderExists_ReturnsAckWithNoFills()
    {
        (BinanceTestnetOrderGatewayClient client, _) = CreateSut((_, _) => JsonResponse(HttpStatusCode.OK, OpenLimitOrderJson));

        ExchangeOrderAck? ack = await client.TryGetOrderAsync(BtcUsdt, TestClientOrderId, CancellationToken.None);

        ack.Should().NotBeNull();
        ack!.Status.Should().Be(ExchangeOrderStatus.New);
        ack.Fills.Should().BeEmpty();
    }

    [Fact]
    public async Task TryGetOrderAsync_OrderDoesNotExist_ReturnsNull()
    {
        (BinanceTestnetOrderGatewayClient client, _) =
            CreateSut((_, _) => JsonResponse(HttpStatusCode.BadRequest, OrderDoesNotExistJson));

        ExchangeOrderAck? ack = await client.TryGetOrderAsync(BtcUsdt, TestClientOrderId, CancellationToken.None);

        ack.Should().BeNull();
    }

    [Fact]
    public async Task TryGetOrderAsync_OtherError_ThrowsOrderRejectedException()
    {
        (BinanceTestnetOrderGatewayClient client, _) =
            CreateSut((_, _) => JsonResponse(HttpStatusCode.BadRequest, InsufficientBalanceJson));

        Func<Task> act = async () => await client.TryGetOrderAsync(BtcUsdt, TestClientOrderId, CancellationToken.None);

        await act.Should().ThrowAsync<OrderRejectedException>();
    }

    // ---- CancelOrderAsync ----

    [Fact]
    public async Task CancelOrderAsync_Success_MapsAck()
    {
        const string cancelResponseJson = """
            {
              "symbol": "BTCUSDT", "orderId": 123457, "clientOrderId": "cancel-abc",
              "price": "49000.00000000", "origQty": "0.01000000", "executedQty": "0.00000000",
              "status": "CANCELED", "type": "LIMIT", "side": "BUY", "updateTime": 1700000001000
            }
            """;
        (BinanceTestnetOrderGatewayClient client, List<HttpRequestMessage> captured) =
            CreateSut((_, _) => JsonResponse(HttpStatusCode.OK, cancelResponseJson));

        ExchangeOrderAck ack = await client.CancelOrderAsync(BtcUsdt, TestClientOrderId, CancellationToken.None);

        ack.Status.Should().Be(ExchangeOrderStatus.Canceled);
        captured[0].Method.Should().Be(HttpMethod.Delete);
        captured[0].RequestUri!.Query.Should().Contain("origClientOrderId=test-order-1");
    }
}
