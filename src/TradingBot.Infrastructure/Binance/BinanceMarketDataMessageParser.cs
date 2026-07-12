using System.Globalization;
using System.Text.Json;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Infrastructure.Binance;

/// <summary>
/// Parses one combined-stream WebSocket message (<c>{"stream":"...","data":{...}}</c>) into a
/// <see cref="MarketDataEvent"/>. The stream *kind* is determined from the <c>stream</c> name
/// suffix rather than the payload's own <c>"e"</c> event-type field, because the bookTicker
/// stream's payload carries no <c>"e"</c> field at all — the stream name is the one signal every
/// stream kind reliably carries. Internal (not private) and covered directly by unit tests with
/// hand-crafted payloads for every stream kind, independent of any live network connection.
/// </summary>
internal static class BinanceMarketDataMessageParser
{
    /// <summary>Returns <see langword="null"/> for a message this parser doesn't recognize
    /// (missing envelope fields, unrecognized stream name) rather than throwing — a single
    /// unparsable message must not tear down the whole WebSocket connection.</summary>
    public static MarketDataEvent? TryParse(string rawMessage, Instant receivedAtUtc)
    {
        using JsonDocument document = JsonDocument.Parse(rawMessage);
        JsonElement root = document.RootElement;

        if (!root.TryGetProperty("stream", out JsonElement streamElement) || !root.TryGetProperty("data", out JsonElement data))
        {
            return null;
        }

        string? streamName = streamElement.GetString();

        if (string.IsNullOrEmpty(streamName))
        {
            return null;
        }

        return TryParseData(streamName, data, receivedAtUtc);
    }

    internal static MarketDataEvent? TryParseData(string streamName, JsonElement data, Instant receivedAtUtc)
    {
        int atIndex = streamName.IndexOf('@');

        if (atIndex <= 0)
        {
            return null;
        }

        Symbol symbol;

        try
        {
            symbol = Symbol.Create(streamName[..atIndex]);
        }
        catch (ArgumentException)
        {
            return null;
        }

        string suffix = streamName[(atIndex + 1)..];

        return suffix switch
        {
            "trade" => MapTrade(symbol, data),
            "aggTrade" => MapAggTrade(symbol, data),
            "ticker" => MapTicker(symbol, data),
            "bookTicker" => MapBookTicker(symbol, data, receivedAtUtc),
            _ when suffix.StartsWith("kline_", StringComparison.Ordinal) => MapKline(symbol, data),
            _ when suffix.StartsWith("depth", StringComparison.Ordinal) => MapDepth(symbol, data),
            _ => null,
        };
    }

    private static TradeEvent MapTrade(Symbol symbol, JsonElement data) => TradeEvent.Create(
        symbol,
        GetInstant(data, "E"),
        data.GetProperty("t").GetInt64(),
        GetDecimal(data, "p"),
        GetDecimal(data, "q"),
        GetInstant(data, "T"),
        data.GetProperty("m").GetBoolean());

    private static AggregateTradeEvent MapAggTrade(Symbol symbol, JsonElement data) => AggregateTradeEvent.Create(
        symbol,
        GetInstant(data, "E"),
        data.GetProperty("a").GetInt64(),
        GetDecimal(data, "p"),
        GetDecimal(data, "q"),
        data.GetProperty("f").GetInt64(),
        data.GetProperty("l").GetInt64(),
        GetInstant(data, "T"),
        data.GetProperty("m").GetBoolean());

    private static TickerEvent MapTicker(Symbol symbol, JsonElement data) => TickerEvent.Create(
        symbol,
        GetInstant(data, "E"),
        GetDecimal(data, "p"),
        GetDecimal(data, "P"),
        GetDecimal(data, "w"),
        GetDecimal(data, "c"),
        GetDecimal(data, "o"),
        GetDecimal(data, "h"),
        GetDecimal(data, "l"),
        GetDecimal(data, "v"),
        GetDecimal(data, "q"),
        GetInstant(data, "O"),
        GetInstant(data, "C"),
        data.GetProperty("n").GetInt64());

    private static KlineEvent MapKline(Symbol symbol, JsonElement data)
    {
        JsonElement k = data.GetProperty("k");

        return KlineEvent.Create(
            symbol,
            GetInstant(data, "E"),
            KlineInterval.Create(k.GetProperty("i").GetString()!),
            GetInstant(k, "t"),
            GetInstant(k, "T"),
            GetDecimal(k, "o"),
            GetDecimal(k, "h"),
            GetDecimal(k, "l"),
            GetDecimal(k, "c"),
            GetDecimal(k, "v"),
            GetDecimal(k, "q"),
            k.GetProperty("n").GetInt64(),
            k.GetProperty("x").GetBoolean());
    }

    private static BookTickerEvent MapBookTicker(Symbol symbol, JsonElement data, Instant receivedAtUtc) => BookTickerEvent.Create(
        symbol,
        receivedAtUtc,
        data.GetProperty("u").GetInt64(),
        GetDecimal(data, "b"),
        GetDecimal(data, "B"),
        GetDecimal(data, "a"),
        GetDecimal(data, "A"));

    private static DepthUpdateEvent MapDepth(Symbol symbol, JsonElement data) => DepthUpdateEvent.Create(
        symbol,
        GetInstant(data, "E"),
        data.GetProperty("U").GetInt64(),
        data.GetProperty("u").GetInt64(),
        MapLevels(data.GetProperty("b")),
        MapLevels(data.GetProperty("a")));

    private static List<OrderBookLevel> MapLevels(JsonElement array)
    {
        List<OrderBookLevel> levels = [];

        foreach (JsonElement level in array.EnumerateArray())
        {
            decimal price = decimal.Parse(level[0].GetString()!, CultureInfo.InvariantCulture);
            decimal quantity = decimal.Parse(level[1].GetString()!, CultureInfo.InvariantCulture);
            levels.Add(OrderBookLevel.Create(price, quantity));
        }

        return levels;
    }

    private static decimal GetDecimal(JsonElement element, string propertyName) =>
        decimal.Parse(element.GetProperty(propertyName).GetString()!, CultureInfo.InvariantCulture);

    private static Instant GetInstant(JsonElement element, string propertyName) =>
        Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(element.GetProperty(propertyName).GetInt64()));
}
