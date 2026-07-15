using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using TradingBot.Application.Exchange;
using TradingBot.Application.Futures;
using TradingBot.Domain.Exchange;
using TradingBot.Domain.Futures;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Infrastructure.Binance;

/// <summary>
/// Calls Binance's public USDS-M futures <c>GET /fapi/v1/exchangeInfo</c> and maps its response
/// into <see cref="FuturesExchangeInformation"/> — the futures analog of
/// <see cref="BinanceExchangeInfoClient"/>, following the identical "parse filters by
/// <c>filterType</c>, skip an unrecognized filter type or unmappable symbol rather than failing
/// the whole response" discipline. Futures' <c>MIN_NOTIONAL</c> filter carries its single value
/// under the field name <c>notional</c> (not <c>minNotional</c>, spot's field name for the same
/// concept) — a genuine wire-format difference between the two APIs, not an oversight.
/// </summary>
public sealed partial class BinanceFuturesExchangeInfoClient(
    ResilientHttpRequestExecutor executor, BinanceRestClientOptions options, ILogger<BinanceFuturesExchangeInfoClient> logger)
    : IFuturesExchangeInfoClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<FuturesExchangeInformation> GetExchangeInfoAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await executor
            .SendAsync(() => new HttpRequestMessage(HttpMethod.Get, $"{options.BaseUrl}/fapi/v1/exchangeInfo"), cancellationToken)
            .ConfigureAwait(false);

        BinanceFuturesExchangeInfoDto dto = await response.Content
            .ReadFromJsonAsync<BinanceFuturesExchangeInfoDto>(JsonOptions, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ExchangeRequestException("Binance futures exchangeInfo response deserialized to null.");

        Instant serverTime = Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(dto.ServerTime));

        IReadOnlyList<RateLimitRule> rateLimits = [.. dto.RateLimits.Select(r =>
            RateLimitRule.Create(r.RateLimitType, r.Interval, r.IntervalNum, r.Limit))];

        List<FuturesSymbolInfo> symbols = [];

        foreach (BinanceFuturesSymbolDto symbolDto in dto.Symbols)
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

        return FuturesExchangeInformation.Create(serverTime, rateLimits, symbols);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipping unmappable futures exchangeInfo symbol '{Symbol}': {Reason}")]
    private static partial void LogSkippedSymbol(ILogger logger, string symbol, string reason);

    private static FuturesSymbolInfo MapSymbol(BinanceFuturesSymbolDto symbolDto)
    {
        (PriceFilter? priceFilter, LotSizeFilter? lotSizeFilter, LotSizeFilter? marketLotSizeFilter, NotionalFilter? notionalFilter) =
            MapFilters(symbolDto.Filters);

        return FuturesSymbolInfo.Create(
            Symbol.Create(symbolDto.Symbol),
            SymbolTradingStatus.Create(symbolDto.Status),
            Asset.Create(symbolDto.BaseAsset),
            Asset.Create(symbolDto.QuoteAsset),
            Asset.Create(symbolDto.MarginAsset),
            symbolDto.PricePrecision,
            symbolDto.QuantityPrecision,
            priceFilter,
            lotSizeFilter,
            marketLotSizeFilter,
            notionalFilter);
    }

    private static (PriceFilter? Price, LotSizeFilter? LotSize, LotSizeFilter? MarketLotSize, NotionalFilter? Notional) MapFilters(
        List<JsonElement> filters)
    {
        PriceFilter? priceFilter = null;
        LotSizeFilter? lotSizeFilter = null;
        LotSizeFilter? marketLotSizeFilter = null;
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

                case "MARKET_LOT_SIZE":
                    marketLotSizeFilter = LotSizeFilter.Create(
                        GetDecimal(filter, "minQty"), GetDecimal(filter, "maxQty"), GetDecimal(filter, "stepSize"));
                    break;

                case "MIN_NOTIONAL":
                    // Futures' MIN_NOTIONAL carries its value under "notional", not spot's
                    // "minNotional" — a genuine field-name difference, not a bug.
                    notionalFilter = NotionalFilter.Create(GetDecimal(filter, "notional"), 0m, false, false);
                    break;
            }
        }

        return (priceFilter, lotSizeFilter, marketLotSizeFilter, notionalFilter);
    }

    private static decimal GetDecimal(JsonElement filter, string propertyName) =>
        decimal.Parse(filter.GetProperty(propertyName).GetString()!, CultureInfo.InvariantCulture);

    private sealed record BinanceFuturesExchangeInfoDto(
        [property: JsonPropertyName("serverTime")] long ServerTime,
        [property: JsonPropertyName("rateLimits")] List<BinanceRateLimitDto> RateLimits,
        [property: JsonPropertyName("symbols")] List<BinanceFuturesSymbolDto> Symbols);

    private sealed record BinanceRateLimitDto(
        [property: JsonPropertyName("rateLimitType")] string RateLimitType,
        [property: JsonPropertyName("interval")] string Interval,
        [property: JsonPropertyName("intervalNum")] int IntervalNum,
        [property: JsonPropertyName("limit")] int Limit);

    private sealed record BinanceFuturesSymbolDto(
        [property: JsonPropertyName("symbol")] string Symbol,
        [property: JsonPropertyName("status")] string Status,
        [property: JsonPropertyName("baseAsset")] string BaseAsset,
        [property: JsonPropertyName("quoteAsset")] string QuoteAsset,
        [property: JsonPropertyName("marginAsset")] string MarginAsset,
        [property: JsonPropertyName("pricePrecision")] int PricePrecision,
        [property: JsonPropertyName("quantityPrecision")] int QuantityPrecision,
        [property: JsonPropertyName("filters")] List<JsonElement> Filters);
}
