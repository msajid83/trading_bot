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

/// <summary>Calls Binance's public USDS-M futures <c>GET /fapi/v1/premiumIndex</c> endpoint for
/// one symbol and maps its response into a <see cref="MarkPriceSample"/>.</summary>
public sealed class BinanceFuturesMarkPriceClient(ResilientHttpRequestExecutor executor, BinanceRestClientOptions options)
    : IFuturesMarkPriceClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<MarkPriceSample> GetMarkPriceAsync(Symbol symbol, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await executor
            .SendAsync(() => new HttpRequestMessage(HttpMethod.Get, $"{options.BaseUrl}/fapi/v1/premiumIndex?symbol={symbol.Value}"), cancellationToken)
            .ConfigureAwait(false);

        BinancePremiumIndexDto dto = await response.Content
            .ReadFromJsonAsync<BinancePremiumIndexDto>(JsonOptions, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ExchangeRequestException("Binance futures premiumIndex response deserialized to null.");

        return MarkPriceSample.Create(
            symbol,
            GetDecimal(dto.MarkPrice),
            GetDecimal(dto.IndexPrice),
            GetDecimalOrDefault(dto.EstimatedSettlePrice),
            GetDecimal(dto.LastFundingRate),
            Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(dto.NextFundingTime)),
            Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(dto.Time)));
    }

    private static decimal GetDecimal(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);

    private static decimal GetDecimalOrDefault(string? value) =>
        value is null ? 0m : decimal.Parse(value, CultureInfo.InvariantCulture);

    private sealed record BinancePremiumIndexDto(
        [property: JsonPropertyName("markPrice")] string MarkPrice,
        [property: JsonPropertyName("indexPrice")] string IndexPrice,
        [property: JsonPropertyName("estimatedSettlePrice")] string? EstimatedSettlePrice,
        [property: JsonPropertyName("lastFundingRate")] string LastFundingRate,
        [property: JsonPropertyName("nextFundingTime")] long NextFundingTime,
        [property: JsonPropertyName("time")] long Time);
}
