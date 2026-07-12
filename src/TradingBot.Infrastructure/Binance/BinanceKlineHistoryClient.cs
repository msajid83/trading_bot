using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using TradingBot.Application.Exchange;
using TradingBot.Application.MarketData;
using TradingBot.Domain.Candles;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Infrastructure.Binance;

/// <summary>
/// Calls Binance's public <c>GET /api/v3/klines</c> endpoint and maps its response into already-
/// closed <see cref="Candle"/>s for <see cref="Application.MarketData.CandleEngine"/> warm-up.
/// Each kline is a JSON array, not an object (<c>[openTime, open, high, low, close, volume,
/// closeTime, quoteVolume, tradeCount, ...]</c>), so this reads positionally via
/// <see cref="JsonElement"/> indexing rather than a named-property DTO.
/// </summary>
public sealed class BinanceKlineHistoryClient(ResilientHttpRequestExecutor executor, BinanceRestClientOptions options) : IKlineHistoryClient
{
    public async Task<IReadOnlyList<Candle>> GetHistoricalCandlesAsync(
        Symbol symbol, KlineInterval interval, int limit, CancellationToken cancellationToken)
    {
        if (limit <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), limit, "Value must be strictly positive.");
        }

        using HttpResponseMessage response = await executor
            .SendAsync(
                () => new HttpRequestMessage(
                    HttpMethod.Get, $"{options.BaseUrl}/api/v3/klines?symbol={symbol.Value}&interval={interval.Value}&limit={limit}"),
                cancellationToken)
            .ConfigureAwait(false);

        List<JsonElement> klines = await response.Content
            .ReadFromJsonAsync<List<JsonElement>>(cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ExchangeRequestException("Binance klines response deserialized to null.");

        // Every returned bar is treated as a closed, historical fact for warm-up purposes, even
        // though Binance's last element can represent the currently-forming interval — the
        // candle engine's own live trades take over building the current bucket regardless, so
        // this is a snapshot at warm-up time, not a claim that bucket is guaranteed final.
        return [.. klines.Select(k => MapKline(symbol, interval, k))];
    }

    private static Candle MapKline(Symbol symbol, KlineInterval interval, JsonElement kline) => Candle.Create(
        symbol,
        interval,
        Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(kline[0].GetInt64())),
        Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(kline[6].GetInt64())),
        GetDecimal(kline[1]),
        GetDecimal(kline[2]),
        GetDecimal(kline[3]),
        GetDecimal(kline[4]),
        GetDecimal(kline[5]),
        GetDecimal(kline[7]),
        kline[8].GetInt64(),
        isClosed: true);

    private static decimal GetDecimal(JsonElement element) => decimal.Parse(element.GetString()!, CultureInfo.InvariantCulture);
}
