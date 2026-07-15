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

/// <summary>Calls Binance's public USDS-M futures <c>GET /fapi/v1/fundingRate</c> endpoint and
/// maps its response into a list of <see cref="FundingRateEvent"/>, oldest first (Binance's own
/// response order).</summary>
public sealed class BinanceFuturesFundingRateClient(ResilientHttpRequestExecutor executor, BinanceRestClientOptions options)
    : IFuturesFundingRateClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<FundingRateEvent>> GetFundingRateHistoryAsync(Symbol symbol, int limit, CancellationToken cancellationToken)
    {
        Guard.AgainstNegativeOrZero(limit, nameof(limit));

        using HttpResponseMessage response = await executor
            .SendAsync(
                () => new HttpRequestMessage(HttpMethod.Get, $"{options.BaseUrl}/fapi/v1/fundingRate?symbol={symbol.Value}&limit={limit}"),
                cancellationToken)
            .ConfigureAwait(false);

        List<BinanceFundingRateDto> dtos = await response.Content
            .ReadFromJsonAsync<List<BinanceFundingRateDto>>(JsonOptions, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ExchangeRequestException("Binance futures fundingRate response deserialized to null.");

        return [.. dtos.Select(dto => FundingRateEvent.Create(
            symbol, GetDecimal(dto.FundingRate), Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(dto.FundingTime))))];
    }

    private static decimal GetDecimal(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);

    private sealed record BinanceFundingRateDto(
        [property: JsonPropertyName("fundingRate")] string FundingRate,
        [property: JsonPropertyName("fundingTime")] long FundingTime);
}
