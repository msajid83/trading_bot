using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using TradingBot.Application.Exchange;
using TradingBot.Domain.Exchange;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Infrastructure.Binance;

/// <summary>
/// Calls Binance's public <c>GET /api/v3/exchangeInfo</c> and maps its response into
/// <see cref="ExchangeInformation"/>. Each symbol's <c>filters</c> array is parsed by
/// <c>filterType</c> rather than a fixed positional/typed shape — Binance's filter set for a
/// symbol varies and evolves (e.g. <c>MIN_NOTIONAL</c> superseded by <c>NOTIONAL</c>); an
/// unrecognized filter type is skipped rather than failing the whole response. A symbol whose own
/// identity fields don't fit this platform's <see cref="Domain.ValueObjects.Symbol"/>/
/// <see cref="Domain.ValueObjects.Asset"/> format (observed in production: Binance lists at least
/// one promotional/non-alphanumeric symbol name that isn't a real tradeable pair) is skipped and
/// logged rather than failing the entire ~2000-symbol response over one anomalous entry.
/// </summary>
public sealed partial class BinanceExchangeInfoClient(
    ResilientHttpRequestExecutor executor, BinanceRestClientOptions options, ILogger<BinanceExchangeInfoClient> logger)
    : IExchangeInfoClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ExchangeInformation> GetExchangeInfoAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await executor
            .SendAsync(() => new HttpRequestMessage(HttpMethod.Get, $"{options.BaseUrl}/api/v3/exchangeInfo"), cancellationToken)
            .ConfigureAwait(false);

        BinanceExchangeInfoDto dto = await response.Content
            .ReadFromJsonAsync<BinanceExchangeInfoDto>(JsonOptions, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ExchangeRequestException("Binance exchangeInfo response deserialized to null.");

        Instant serverTime = Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(dto.ServerTime));

        IReadOnlyList<RateLimitRule> rateLimits = [.. dto.RateLimits.Select(r =>
            RateLimitRule.Create(r.RateLimitType, r.Interval, r.IntervalNum, r.Limit))];

        List<ExchangeSymbolInfo> symbols = [];

        foreach (BinanceSymbolDto symbolDto in dto.Symbols)
        {
            try
            {
                symbols.Add(MapSymbol(symbolDto));
            }
            catch (ArgumentException ex)
            {
                LogSkippedSymbol(logger, symbolDto.Symbol, ex.Message);
            }
        }

        return ExchangeInformation.Create(dto.Timezone, serverTime, rateLimits, symbols);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipping unmappable exchangeInfo symbol '{Symbol}': {Reason}")]
    private static partial void LogSkippedSymbol(ILogger logger, string symbol, string reason);

    private static ExchangeSymbolInfo MapSymbol(BinanceSymbolDto symbolDto)
    {
        (PriceFilter? priceFilter, LotSizeFilter? lotSizeFilter, NotionalFilter? notionalFilter) = MapFilters(symbolDto.Filters);

        return ExchangeSymbolInfo.Create(
            Symbol.Create(symbolDto.Symbol),
            SymbolTradingStatus.Create(symbolDto.Status),
            Asset.Create(symbolDto.BaseAsset),
            symbolDto.BaseAssetPrecision,
            Asset.Create(symbolDto.QuoteAsset),
            symbolDto.QuoteAssetPrecision,
            symbolDto.IsSpotTradingAllowed,
            priceFilter,
            lotSizeFilter,
            notionalFilter);
    }

    private static (PriceFilter? Price, LotSizeFilter? LotSize, NotionalFilter? Notional) MapFilters(List<JsonElement> filters)
    {
        PriceFilter? priceFilter = null;
        LotSizeFilter? lotSizeFilter = null;
        NotionalFilter? notionalFilter = null;

        foreach (JsonElement filter in filters)
        {
            string? filterType = filter.TryGetProperty("filterType", out JsonElement typeElement) ? typeElement.GetString() : null;

            switch (filterType)
            {
                case "PRICE_FILTER":
                    priceFilter = PriceFilter.Create(
                        GetDecimal(filter, "minPrice"), GetDecimal(filter, "maxPrice"), GetDecimal(filter, "tickSize"));
                    break;

                case "LOT_SIZE":
                    lotSizeFilter = LotSizeFilter.Create(
                        GetDecimal(filter, "minQty"), GetDecimal(filter, "maxQty"), GetDecimal(filter, "stepSize"));
                    break;

                case "NOTIONAL":
                    notionalFilter = NotionalFilter.Create(
                        GetDecimal(filter, "minNotional"),
                        GetDecimalOrDefault(filter, "maxNotional"),
                        GetBoolOrDefault(filter, "applyMinToMarket"),
                        GetBoolOrDefault(filter, "applyMaxToMarket"));
                    break;

                case "MIN_NOTIONAL" when notionalFilter is null:
                    // Legacy filter, only used if the newer NOTIONAL filter isn't present.
                    notionalFilter = NotionalFilter.Create(
                        GetDecimal(filter, "minNotional"), 0m, GetBoolOrDefault(filter, "applyToMarket"), false);
                    break;
            }
        }

        return (priceFilter, lotSizeFilter, notionalFilter);
    }

    private static decimal GetDecimal(JsonElement filter, string propertyName) =>
        decimal.Parse(filter.GetProperty(propertyName).GetString()!, CultureInfo.InvariantCulture);

    private static decimal GetDecimalOrDefault(JsonElement filter, string propertyName) =>
        filter.TryGetProperty(propertyName, out JsonElement value) && value.GetString() is { } text
            ? decimal.Parse(text, CultureInfo.InvariantCulture)
            : 0m;

    private static bool GetBoolOrDefault(JsonElement filter, string propertyName) =>
        filter.TryGetProperty(propertyName, out JsonElement value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False && value.GetBoolean();

    private sealed record BinanceExchangeInfoDto(
        [property: JsonPropertyName("timezone")] string Timezone,
        [property: JsonPropertyName("serverTime")] long ServerTime,
        [property: JsonPropertyName("rateLimits")] List<BinanceRateLimitDto> RateLimits,
        [property: JsonPropertyName("symbols")] List<BinanceSymbolDto> Symbols);

    private sealed record BinanceRateLimitDto(
        [property: JsonPropertyName("rateLimitType")] string RateLimitType,
        [property: JsonPropertyName("interval")] string Interval,
        [property: JsonPropertyName("intervalNum")] int IntervalNum,
        [property: JsonPropertyName("limit")] int Limit);

    private sealed record BinanceSymbolDto(
        [property: JsonPropertyName("symbol")] string Symbol,
        [property: JsonPropertyName("status")] string Status,
        [property: JsonPropertyName("baseAsset")] string BaseAsset,
        [property: JsonPropertyName("baseAssetPrecision")] int BaseAssetPrecision,
        [property: JsonPropertyName("quoteAsset")] string QuoteAsset,
        [property: JsonPropertyName("quoteAssetPrecision")] int QuoteAssetPrecision,
        [property: JsonPropertyName("isSpotTradingAllowed")] bool IsSpotTradingAllowed,
        [property: JsonPropertyName("filters")] List<JsonElement> Filters);
}
