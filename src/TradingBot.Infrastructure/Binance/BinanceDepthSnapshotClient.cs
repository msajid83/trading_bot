using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using TradingBot.Application.Exchange;
using TradingBot.Application.MarketData;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Infrastructure.Binance;

/// <summary>Calls Binance's public <c>GET /api/v3/depth</c> and maps its response into an
/// <see cref="OrderBookSnapshot"/> — the starting point <see cref="OrderBookSynchronizer"/>
/// reconciles against the live diff stream.</summary>
public sealed class BinanceDepthSnapshotClient(
    ResilientHttpRequestExecutor executor, BinanceRestClientOptions options, TimeProvider timeProvider) : IDepthSnapshotClient
{
    private const int DefaultLimit = 1000;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<OrderBookSnapshot> GetSnapshotAsync(Symbol symbol, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await executor
            .SendAsync(
                () => new HttpRequestMessage(
                    HttpMethod.Get, $"{options.BaseUrl}/api/v3/depth?symbol={symbol.Value}&limit={DefaultLimit}"),
                cancellationToken)
            .ConfigureAwait(false);

        BinanceDepthDto dto = await response.Content
            .ReadFromJsonAsync<BinanceDepthDto>(JsonOptions, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ExchangeRequestException("Binance depth snapshot response deserialized to null.");

        return OrderBookSnapshot.Create(
            symbol,
            dto.LastUpdateId,
            [.. dto.Bids.Select(MapLevel)],
            [.. dto.Asks.Select(MapLevel)],
            Instant.FromUtc(timeProvider.GetUtcNow()));
    }

    private static OrderBookLevel MapLevel(List<string> level) =>
        OrderBookLevel.Create(
            decimal.Parse(level[0], CultureInfo.InvariantCulture),
            decimal.Parse(level[1], CultureInfo.InvariantCulture));

    private sealed record BinanceDepthDto(
        [property: JsonPropertyName("lastUpdateId")] long LastUpdateId,
        [property: JsonPropertyName("bids")] List<List<string>> Bids,
        [property: JsonPropertyName("asks")] List<List<string>> Asks);
}
