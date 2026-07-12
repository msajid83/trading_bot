using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using TradingBot.Application.Execution;
using TradingBot.Application.Security;
using TradingBot.Domain.Account;
using TradingBot.Domain.Orders;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Infrastructure.Binance;

/// <summary>
/// Calls Binance Spot <b>Testnet</b>'s (<c>https://testnet.binance.vision</c>) signed order
/// endpoints: <c>POST /api/v3/order</c> (place), <c>GET /api/v3/order</c> (query, the
/// unknown-state-resolution primitive), and <c>DELETE /api/v3/order</c> (cancel). Built the same
/// way as every other signed Binance client in this codebase (<see cref="BinanceRequestSigner"/>,
/// <c>X-MBX-APIKEY</c> header, never the secret itself) but against
/// <see cref="BinanceRestClientOptions.Testnet"/> exclusively, using its own dedicated credential
/// pair (<see cref="BinanceTestnetApiCredentialReader"/>) — this type has no constructor path to
/// the production host, so it structurally cannot place a live order regardless of caller intent.
/// </summary>
public sealed class BinanceTestnetOrderGatewayClient(
    ResilientHttpRequestExecutor executor, BinanceRestClientOptions options, ISecretVault secretVault, TimeProvider timeProvider)
    : IOrderGatewayClient
{
    private const long RecvWindowMilliseconds = 5000;
    private const int OrderDoesNotExistErrorCode = -2013;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ExchangeOrderAck> PlaceOrderAsync(OrderPlacementRequest request, CancellationToken cancellationToken)
    {
        Guard.AgainstNull(request, nameof(request));

        var parameters = new List<(string Key, string Value)>
        {
            ("symbol", request.Symbol.Value),
            ("side", MapSide(request.Side)),
            ("type", MapType(request.Type)),
            ("quantity", FormatDecimal(request.Quantity.Value)),
            ("newClientOrderId", request.ClientOrderId.Value),
            ("newOrderRespType", "FULL"),
        };

        if (request.Type == OrderType.Limit)
        {
            parameters.Add(("timeInForce", MapTimeInForce(request.TimeInForce)));
            parameters.Add(("price", FormatDecimal(request.LimitPrice!.Value.Value)));
        }

        (string apiKey, string apiSecret) = await BinanceTestnetApiCredentialReader.ReadAsync(secretVault, cancellationToken).ConfigureAwait(false);

        using HttpResponseMessage response = await executor
            .SendAsync(() => BuildSignedRequest(HttpMethod.Post, "/api/v3/order", parameters, apiKey, apiSecret), cancellationToken)
            .ConfigureAwait(false);

        return await ReadOrderResponseAsync(response, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ExchangeOrderAck?> TryGetOrderAsync(Symbol symbol, ClientOrderId clientOrderId, CancellationToken cancellationToken)
    {
        var parameters = new List<(string Key, string Value)>
        {
            ("symbol", symbol.Value),
            ("origClientOrderId", clientOrderId.Value),
        };

        (string apiKey, string apiSecret) = await BinanceTestnetApiCredentialReader.ReadAsync(secretVault, cancellationToken).ConfigureAwait(false);

        using HttpResponseMessage response = await executor
            .SendAsync(() => BuildSignedRequest(HttpMethod.Get, "/api/v3/order", parameters, apiKey, apiSecret), cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            BinanceErrorDto error = await ReadErrorAsync(response, cancellationToken).ConfigureAwait(false);
            if (error.Code == OrderDoesNotExistErrorCode)
            {
                return null;
            }

            throw new OrderRejectedException(error.Code, error.Msg);
        }

        return await ParseOrderAckAsync(response, includeFills: false, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ExchangeOrderAck> CancelOrderAsync(Symbol symbol, ClientOrderId clientOrderId, CancellationToken cancellationToken)
    {
        var parameters = new List<(string Key, string Value)>
        {
            ("symbol", symbol.Value),
            ("origClientOrderId", clientOrderId.Value),
        };

        (string apiKey, string apiSecret) = await BinanceTestnetApiCredentialReader.ReadAsync(secretVault, cancellationToken).ConfigureAwait(false);

        using HttpResponseMessage response = await executor
            .SendAsync(() => BuildSignedRequest(HttpMethod.Delete, "/api/v3/order", parameters, apiKey, apiSecret), cancellationToken)
            .ConfigureAwait(false);

        return await ReadOrderResponseAsync(response, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<ExchangeOrderAck> ReadOrderResponseAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
        {
            BinanceErrorDto error = await ReadErrorAsync(response, cancellationToken).ConfigureAwait(false);
            throw new OrderRejectedException(error.Code, error.Msg);
        }

        return await ParseOrderAckAsync(response, includeFills: true, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<ExchangeOrderAck> ParseOrderAckAsync(HttpResponseMessage response, bool includeFills, CancellationToken cancellationToken)
    {
        BinanceOrderResponseDto dto = await response.Content
            .ReadFromJsonAsync<BinanceOrderResponseDto>(JsonOptions, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new Application.Exchange.ExchangeRequestException("Binance order response deserialized to null.");

        IReadOnlyList<ExchangeOrderFill> fills = includeFills && dto.Fills is { } dtoFills
            ? [.. dtoFills.Select(f => new ExchangeOrderFill(
                Price.Create(GetDecimal(f.Price)), Quantity.Create(GetDecimal(f.Qty)), GetDecimal(f.Commission), Asset.Create(f.CommissionAsset)))]
            : [];

        long transactTimeMs = dto.TransactTime ?? dto.UpdateTime ?? dto.Time ?? timeProviderFallback;

        return new ExchangeOrderAck(
            dto.OrderId.ToString(CultureInfo.InvariantCulture),
            ClientOrderId.Create(dto.ClientOrderId),
            ExchangeOrderStatus.Create(dto.Status),
            GetDecimal(dto.ExecutedQty),
            fills,
            Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(transactTimeMs)));
    }

    // A response always carries at least one of transactTime/updateTime/time in practice; this is
    // only reached if Binance's contract were ever violated, and 0 (Unix epoch) is an obviously
    // wrong, easy-to-spot sentinel rather than silently using the request's own clock.
    private const long timeProviderFallback = 0;

    private static async Task<BinanceErrorDto> ReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            BinanceErrorDto? error = await response.Content
                .ReadFromJsonAsync<BinanceErrorDto>(JsonOptions, cancellationToken)
                .ConfigureAwait(false);

            return error ?? new BinanceErrorDto(-1, $"HTTP {(int)response.StatusCode} with an unparseable body.");
        }
        catch (JsonException)
        {
            return new BinanceErrorDto(-1, $"HTTP {(int)response.StatusCode} with a non-JSON body.");
        }
    }

    private HttpRequestMessage BuildSignedRequest(HttpMethod method, string path, List<(string Key, string Value)> parameters, string apiKey, string apiSecret)
    {
        long timestampMs = timeProvider.GetUtcNow().ToUnixTimeMilliseconds();
        string baseQuery = string.Join('&', parameters.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value)}"));
        baseQuery += $"&timestamp={timestampMs}&recvWindow={RecvWindowMilliseconds}";
        string signature = BinanceRequestSigner.Sign(apiSecret, baseQuery);

        var request = new HttpRequestMessage(method, $"{options.BaseUrl}{path}?{baseQuery}&signature={signature}");
        request.Headers.Add("X-MBX-APIKEY", apiKey);
        return request;
    }

    private static string MapSide(TradeSide side) => side == TradeSide.Buy ? "BUY" : "SELL";

    private static string MapType(OrderType type) => type == OrderType.Market ? "MARKET" : "LIMIT";

    private static string MapTimeInForce(TimeInForce timeInForce) => timeInForce switch
    {
        TimeInForce.GoodTilCanceled => "GTC",
        TimeInForce.ImmediateOrCancel => "IOC",
        TimeInForce.FillOrKill => "FOK",
        _ => throw new ArgumentOutOfRangeException(nameof(timeInForce), timeInForce, "Unknown time-in-force."),
    };

    private static string FormatDecimal(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);

    private static decimal GetDecimal(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);

    private sealed record BinanceErrorDto(
        [property: JsonPropertyName("code")] int Code,
        [property: JsonPropertyName("msg")] string Msg);

    private sealed record BinanceOrderResponseDto(
        [property: JsonPropertyName("symbol")] string Symbol,
        [property: JsonPropertyName("orderId")] long OrderId,
        [property: JsonPropertyName("clientOrderId")] string ClientOrderId,
        [property: JsonPropertyName("price")] string Price,
        [property: JsonPropertyName("origQty")] string OrigQty,
        [property: JsonPropertyName("executedQty")] string ExecutedQty,
        [property: JsonPropertyName("status")] string Status,
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("side")] string Side,
        [property: JsonPropertyName("transactTime")] long? TransactTime,
        [property: JsonPropertyName("time")] long? Time,
        [property: JsonPropertyName("updateTime")] long? UpdateTime,
        [property: JsonPropertyName("fills")] List<BinanceFillDto>? Fills);

    private sealed record BinanceFillDto(
        [property: JsonPropertyName("price")] string Price,
        [property: JsonPropertyName("qty")] string Qty,
        [property: JsonPropertyName("commission")] string Commission,
        [property: JsonPropertyName("commissionAsset")] string CommissionAsset);
}
