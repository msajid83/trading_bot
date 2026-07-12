using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using TradingBot.Application.Account;
using TradingBot.Application.Exchange;
using TradingBot.Application.Security;
using TradingBot.Domain.Account;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Infrastructure.Binance;

/// <summary>
/// Calls Binance's signed (HMAC-authenticated) account-read REST endpoints. Every request is
/// built the same way: a query string carrying <c>timestamp</c>/<c>recvWindow</c> (plus any
/// endpoint-specific parameters), HMAC-SHA256-signed with the vaulted API secret
/// (<see cref="BinanceRequestSigner"/>), and sent with the API key in the <c>X-MBX-APIKEY</c>
/// header — never the secret itself, which never leaves this process as anything but the
/// signature it produced. No method here places or cancels an order; this stage is read-only by
/// design.
/// </summary>
public sealed class BinanceAccountClient(
    ResilientHttpRequestExecutor executor, BinanceRestClientOptions options, ISecretVault secretVault, TimeProvider timeProvider)
    : IAccountClient
{
    // Binance's own recommended default; also the "Unhealthy" clock-drift threshold this
    // platform already uses (ADR 0009) — a signed request's timestamp tolerance and the clock
    // drift that would make it fail are the same underlying budget.
    private const long RecvWindowMilliseconds = 5000;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<AccountSnapshot> GetAccountSnapshotAsync(CancellationToken cancellationToken)
    {
        (string apiKey, string apiSecret) = await BinanceApiCredentialReader.ReadAsync(secretVault, cancellationToken).ConfigureAwait(false);

        using HttpResponseMessage response = await executor
            .SendAsync(() => BuildSignedRequest(HttpMethod.Get, "/api/v3/account", null, apiKey, apiSecret), cancellationToken)
            .ConfigureAwait(false);

        BinanceAccountDto dto = await response.Content
            .ReadFromJsonAsync<BinanceAccountDto>(JsonOptions, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ExchangeRequestException("Binance account response deserialized to null.");

        AccountPermissions permissions = AccountPermissions.Create(dto.CanTrade, dto.CanWithdraw, dto.CanDeposit, dto.Permissions);
        IReadOnlyList<AccountBalance> balances = [.. dto.Balances.Select(b =>
            AccountBalance.Create(Asset.Create(b.Asset), GetDecimal(b.Free), GetDecimal(b.Locked)))];

        return AccountSnapshot.Create(
            permissions, balances, dto.CommissionRates.Maker, dto.CommissionRates.Taker,
            Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(dto.UpdateTime)));
    }

    public async Task<IReadOnlyList<OrderRecord>> GetOpenOrdersAsync(Symbol? symbol, CancellationToken cancellationToken)
    {
        string? query = symbol is { } s ? $"symbol={s.Value}" : null;
        return await GetOrdersAsync("/api/v3/openOrders", query, cancellationToken).ConfigureAwait(false);
    }

    public Task<IReadOnlyList<OrderRecord>> GetOrderHistoryAsync(Symbol symbol, CancellationToken cancellationToken) =>
        GetOrdersAsync("/api/v3/allOrders", $"symbol={symbol.Value}", cancellationToken);

    public async Task<IReadOnlyList<TradeRecord>> GetTradeHistoryAsync(Symbol symbol, CancellationToken cancellationToken)
    {
        (string apiKey, string apiSecret) = await BinanceApiCredentialReader.ReadAsync(secretVault, cancellationToken).ConfigureAwait(false);

        using HttpResponseMessage response = await executor
            .SendAsync(() => BuildSignedRequest(HttpMethod.Get, "/api/v3/myTrades", $"symbol={symbol.Value}", apiKey, apiSecret), cancellationToken)
            .ConfigureAwait(false);

        List<BinanceTradeDto> dtos = await response.Content
            .ReadFromJsonAsync<List<BinanceTradeDto>>(JsonOptions, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ExchangeRequestException("Binance trade history response deserialized to null.");

        return [.. dtos.Select(t => TradeRecord.Create(
            symbol, t.Id, t.OrderId, GetDecimal(t.Price), GetDecimal(t.Qty), GetDecimal(t.Commission),
            Asset.Create(t.CommissionAsset), t.IsBuyer, t.IsMaker, Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(t.Time))))];
    }

    private async Task<IReadOnlyList<OrderRecord>> GetOrdersAsync(string path, string? extraQuery, CancellationToken cancellationToken)
    {
        (string apiKey, string apiSecret) = await BinanceApiCredentialReader.ReadAsync(secretVault, cancellationToken).ConfigureAwait(false);

        using HttpResponseMessage response = await executor
            .SendAsync(() => BuildSignedRequest(HttpMethod.Get, path, extraQuery, apiKey, apiSecret), cancellationToken)
            .ConfigureAwait(false);

        List<BinanceOrderDto> dtos = await response.Content
            .ReadFromJsonAsync<List<BinanceOrderDto>>(JsonOptions, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ExchangeRequestException("Binance order response deserialized to null.");

        return [.. dtos.Select(MapOrder)];
    }

    private static OrderRecord MapOrder(BinanceOrderDto dto) => OrderRecord.Create(
        Symbol.Create(dto.Symbol),
        dto.OrderId,
        dto.ClientOrderId,
        string.Equals(dto.Side, "BUY", StringComparison.OrdinalIgnoreCase) ? TradeSide.Buy : TradeSide.Sell,
        ExchangeOrderType.Create(dto.Type),
        ExchangeOrderStatus.Create(dto.Status),
        GetDecimal(dto.Price),
        GetDecimal(dto.OrigQty),
        GetDecimal(dto.ExecutedQty),
        Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(dto.Time)),
        Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(dto.UpdateTime)));

    private HttpRequestMessage BuildSignedRequest(HttpMethod method, string path, string? extraQuery, string apiKey, string apiSecret)
    {
        long timestampMs = timeProvider.GetUtcNow().ToUnixTimeMilliseconds();
        string baseQuery = string.IsNullOrEmpty(extraQuery)
            ? $"timestamp={timestampMs}&recvWindow={RecvWindowMilliseconds}"
            : $"{extraQuery}&timestamp={timestampMs}&recvWindow={RecvWindowMilliseconds}";
        string signature = BinanceRequestSigner.Sign(apiSecret, baseQuery);

        var request = new HttpRequestMessage(method, $"{options.BaseUrl}{path}?{baseQuery}&signature={signature}");
        request.Headers.Add("X-MBX-APIKEY", apiKey);
        return request;
    }

    private static decimal GetDecimal(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);

    private sealed record BinanceAccountDto(
        [property: JsonPropertyName("canTrade")] bool CanTrade,
        [property: JsonPropertyName("canWithdraw")] bool CanWithdraw,
        [property: JsonPropertyName("canDeposit")] bool CanDeposit,
        [property: JsonPropertyName("updateTime")] long UpdateTime,
        [property: JsonPropertyName("commissionRates")] BinanceCommissionRatesDto CommissionRates,
        [property: JsonPropertyName("balances")] List<BinanceBalanceDto> Balances,
        [property: JsonPropertyName("permissions")] List<string> Permissions);

    private sealed record BinanceCommissionRatesDto(
        [property: JsonPropertyName("maker")] string MakerRaw,
        [property: JsonPropertyName("taker")] string TakerRaw)
    {
        // Computed, not a wire field — without [JsonIgnore], System.Text.Json's Web naming
        // policy would map this to "maker" too and collide with MakerRaw's explicit
        // JsonPropertyName("maker") at JsonTypeInfo build time.
        [JsonIgnore]
        public decimal Maker => GetDecimal(MakerRaw);

        [JsonIgnore]
        public decimal Taker => GetDecimal(TakerRaw);
    }

    private sealed record BinanceBalanceDto(
        [property: JsonPropertyName("asset")] string Asset,
        [property: JsonPropertyName("free")] string Free,
        [property: JsonPropertyName("locked")] string Locked);

    private sealed record BinanceOrderDto(
        [property: JsonPropertyName("symbol")] string Symbol,
        [property: JsonPropertyName("orderId")] long OrderId,
        [property: JsonPropertyName("clientOrderId")] string ClientOrderId,
        [property: JsonPropertyName("price")] string Price,
        [property: JsonPropertyName("origQty")] string OrigQty,
        [property: JsonPropertyName("executedQty")] string ExecutedQty,
        [property: JsonPropertyName("status")] string Status,
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("side")] string Side,
        [property: JsonPropertyName("time")] long Time,
        [property: JsonPropertyName("updateTime")] long UpdateTime);

    private sealed record BinanceTradeDto(
        [property: JsonPropertyName("id")] long Id,
        [property: JsonPropertyName("orderId")] long OrderId,
        [property: JsonPropertyName("price")] string Price,
        [property: JsonPropertyName("qty")] string Qty,
        [property: JsonPropertyName("commission")] string Commission,
        [property: JsonPropertyName("commissionAsset")] string CommissionAsset,
        [property: JsonPropertyName("time")] long Time,
        [property: JsonPropertyName("isBuyer")] bool IsBuyer,
        [property: JsonPropertyName("isMaker")] bool IsMaker);
}
