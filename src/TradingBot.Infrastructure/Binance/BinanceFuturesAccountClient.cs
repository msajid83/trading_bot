using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using TradingBot.Application.Exchange;
using TradingBot.Application.Futures;
using TradingBot.Application.Security;
using TradingBot.Domain.Futures;
using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Infrastructure.Binance;

/// <summary>
/// Calls Binance's signed (HMAC-authenticated) USDS-M futures account-read REST endpoints — the
/// futures analog of <see cref="BinanceAccountClient"/>, reusing the identical signing/timestamp/
/// header discipline (<see cref="BinanceRequestSigner"/>, <c>X-MBX-APIKEY</c> header, never the
/// secret itself leaving this process). Read-only by design: no method here places, cancels, or
/// modifies anything, and no futures order-execution client exists anywhere in this codebase.
/// </summary>
public sealed class BinanceFuturesAccountClient(
    ResilientHttpRequestExecutor executor, BinanceRestClientOptions options, ISecretVault secretVault, TimeProvider timeProvider)
    : IFuturesAccountClient
{
    private const long RecvWindowMilliseconds = 5000;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<FuturesAccountSnapshot> GetAccountSnapshotAsync(CancellationToken cancellationToken)
    {
        (string apiKey, string apiSecret) = await BinanceFuturesTestnetApiCredentialReader.ReadAsync(secretVault, cancellationToken).ConfigureAwait(false);

        using HttpResponseMessage response = await executor
            .SendAsync(() => BuildSignedRequest("/fapi/v2/account", apiKey, apiSecret), cancellationToken)
            .ConfigureAwait(false);

        BinanceFuturesAccountDto dto = await response.Content
            .ReadFromJsonAsync<BinanceFuturesAccountDto>(JsonOptions, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ExchangeRequestException("Binance futures account response deserialized to null.");

        IReadOnlyList<FuturesPosition> positions = [.. dto.Positions.Select(MapPosition)];

        return FuturesAccountSnapshot.Create(
            dto.CanTrade, GetDecimal(dto.TotalWalletBalance), GetDecimal(dto.TotalMarginBalance),
            GetDecimal(dto.TotalUnrealizedProfit), GetDecimal(dto.TotalMaintMargin), GetDecimal(dto.AvailableBalance),
            positions, Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(dto.UpdateTime)));
    }

    public async Task<PositionMode> GetPositionModeAsync(CancellationToken cancellationToken)
    {
        (string apiKey, string apiSecret) = await BinanceFuturesTestnetApiCredentialReader.ReadAsync(secretVault, cancellationToken).ConfigureAwait(false);

        using HttpResponseMessage response = await executor
            .SendAsync(() => BuildSignedRequest("/fapi/v1/positionSide/dual", apiKey, apiSecret), cancellationToken)
            .ConfigureAwait(false);

        BinancePositionSideDualDto dto = await response.Content
            .ReadFromJsonAsync<BinancePositionSideDualDto>(JsonOptions, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ExchangeRequestException("Binance futures positionSide/dual response deserialized to null.");

        return dto.DualSidePosition ? PositionMode.Hedge : PositionMode.OneWay;
    }

    private static FuturesPosition MapPosition(BinanceFuturesPositionDto dto) => FuturesPosition.Create(
        Symbol.Create(dto.Symbol),
        MapPositionSide(dto.PositionSide),
        dto.Isolated ? MarginType.Isolated : MarginType.Cross,
        int.Parse(dto.Leverage, CultureInfo.InvariantCulture),
        GetDecimal(dto.EntryPrice),
        GetDecimal(dto.PositionAmt),
        GetDecimal(dto.UnrealizedProfit),
        GetDecimal(dto.IsolatedWallet),
        Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(dto.UpdateTime)));

    private static PositionSide? MapPositionSide(string positionSide) => positionSide switch
    {
        "LONG" => PositionSide.Long,
        "SHORT" => PositionSide.Short,
        _ => null, // "BOTH" — one-way mode's fixed sentinel; the real direction is PositionAmt's sign.
    };

    private HttpRequestMessage BuildSignedRequest(string path, string apiKey, string apiSecret)
    {
        long timestampMs = timeProvider.GetUtcNow().ToUnixTimeMilliseconds();
        string baseQuery = $"timestamp={timestampMs}&recvWindow={RecvWindowMilliseconds}";
        string signature = BinanceRequestSigner.Sign(apiSecret, baseQuery);

        var request = new HttpRequestMessage(HttpMethod.Get, $"{options.BaseUrl}{path}?{baseQuery}&signature={signature}");
        request.Headers.Add("X-MBX-APIKEY", apiKey);
        return request;
    }

    private static decimal GetDecimal(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);

    private sealed record BinanceFuturesAccountDto(
        [property: JsonPropertyName("canTrade")] bool CanTrade,
        [property: JsonPropertyName("totalWalletBalance")] string TotalWalletBalance,
        [property: JsonPropertyName("totalMarginBalance")] string TotalMarginBalance,
        [property: JsonPropertyName("totalUnrealizedProfit")] string TotalUnrealizedProfit,
        [property: JsonPropertyName("totalMaintMargin")] string TotalMaintMargin,
        [property: JsonPropertyName("availableBalance")] string AvailableBalance,
        [property: JsonPropertyName("updateTime")] long UpdateTime,
        [property: JsonPropertyName("positions")] List<BinanceFuturesPositionDto> Positions);

    private sealed record BinanceFuturesPositionDto(
        [property: JsonPropertyName("symbol")] string Symbol,
        [property: JsonPropertyName("positionSide")] string PositionSide,
        [property: JsonPropertyName("positionAmt")] string PositionAmt,
        [property: JsonPropertyName("unrealizedProfit")] string UnrealizedProfit,
        [property: JsonPropertyName("isolated")] bool Isolated,
        [property: JsonPropertyName("isolatedWallet")] string IsolatedWallet,
        [property: JsonPropertyName("entryPrice")] string EntryPrice,
        [property: JsonPropertyName("leverage")] string Leverage,
        [property: JsonPropertyName("updateTime")] long UpdateTime);

    private sealed record BinancePositionSideDualDto([property: JsonPropertyName("dualSidePosition")] bool DualSidePosition);
}
