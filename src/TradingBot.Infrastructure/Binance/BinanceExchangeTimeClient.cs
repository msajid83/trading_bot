using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using TradingBot.Application.Exchange;
using TradingBot.Domain.Exchange;
using TradingBot.Domain.Primitives;

namespace TradingBot.Infrastructure.Binance;

/// <summary>Calls Binance's public <c>GET /api/v3/time</c> and pairs the server's reported
/// timestamp with the local send/receive timestamps needed to estimate clock drift.</summary>
public sealed class BinanceExchangeTimeClient(
    ResilientHttpRequestExecutor executor, TimeProvider timeProvider, BinanceRestClientOptions options) : IExchangeTimeClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ExchangeTimeSample> GetServerTimeAsync(CancellationToken cancellationToken)
    {
        Instant sentAt = Instant.FromUtc(timeProvider.GetUtcNow());

        using HttpResponseMessage response = await executor
            .SendAsync(() => new HttpRequestMessage(HttpMethod.Get, $"{options.BaseUrl}/api/v3/time"), cancellationToken)
            .ConfigureAwait(false);

        Instant receivedAt = Instant.FromUtc(timeProvider.GetUtcNow());

        BinanceServerTimeDto dto = await response.Content
            .ReadFromJsonAsync<BinanceServerTimeDto>(JsonOptions, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ExchangeRequestException("Binance server time response deserialized to null.");

        Instant serverTime = Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(dto.ServerTime));

        return ExchangeTimeSample.Create(sentAt, receivedAt, serverTime);
    }

    private sealed record BinanceServerTimeDto([property: JsonPropertyName("serverTime")] long ServerTime);
}
