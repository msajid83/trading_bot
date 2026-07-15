using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using TradingBot.Application.Exchange;
using TradingBot.Application.Futures;
using TradingBot.Domain.Futures;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Infrastructure.Binance;

/// <summary>Calls Binance's public USDS-M futures <c>GET /fapi/v1/openInterest</c> endpoint and
/// maps its response into an <see cref="OpenInterestSample"/>.</summary>
public sealed class BinanceFuturesOpenInterestClient(ResilientHttpRequestExecutor executor, BinanceRestClientOptions options)
    : IFuturesOpenInterestClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<OpenInterestSample> GetOpenInterestAsync(Symbol symbol, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await executor
            .SendAsync(() => new HttpRequestMessage(HttpMethod.Get, $"{options.BaseUrl}/fapi/v1/openInterest?symbol={symbol.Value}"), cancellationToken)
            .ConfigureAwait(false);

        BinanceOpenInterestDto dto = await response.Content
            .ReadFromJsonAsync<BinanceOpenInterestDto>(JsonOptions, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ExchangeRequestException("Binance futures openInterest response deserialized to null.");

        return OpenInterestSample.Create(
            symbol, GetDecimal(dto.OpenInterest), Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(dto.Time)));
    }

    private static decimal GetDecimal(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);

    private sealed record BinanceOpenInterestDto(
        [property: JsonPropertyName("openInterest")] string OpenInterest,
        [property: JsonPropertyName("time")] long Time);
}
