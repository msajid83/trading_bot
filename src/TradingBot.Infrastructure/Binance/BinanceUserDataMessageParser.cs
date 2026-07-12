using System.Globalization;
using System.Text.Json;
using TradingBot.Domain.Account;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Infrastructure.Binance;

/// <summary>
/// Parses one message from Binance's user-data WebSocket stream into a <see cref="UserDataEvent"/>.
/// Unlike the public market-data stream (<see cref="BinanceMarketDataMessageParser"/>), every
/// user-data payload carries a stable <c>"e"</c> event-type field, so this parses by that field
/// directly rather than needing a stream-name fallback. Internal (not private) and covered
/// directly by unit tests with hand-crafted payloads for every event kind, independent of any
/// live connection or real account.
/// </summary>
internal static class BinanceUserDataMessageParser
{
    /// <summary>Returns <see langword="null"/> for a message this parser doesn't recognize
    /// rather than throwing — a single unparsable message must not tear down the whole
    /// connection.</summary>
    public static UserDataEvent? TryParse(string rawMessage)
    {
        using JsonDocument document = JsonDocument.Parse(rawMessage);
        JsonElement root = document.RootElement;

        if (!root.TryGetProperty("e", out JsonElement eventTypeElement))
        {
            return null;
        }

        return eventTypeElement.GetString() switch
        {
            "outboundAccountPosition" => MapAccountUpdate(root),
            "executionReport" => MapOrderUpdate(root),
            "balanceUpdate" => MapBalanceUpdate(root),
            _ => null,
        };
    }

    private static AccountUpdateEvent MapAccountUpdate(JsonElement root)
    {
        List<AccountBalance> balances = [];

        foreach (JsonElement balance in root.GetProperty("B").EnumerateArray())
        {
            balances.Add(AccountBalance.Create(
                Asset.Create(balance.GetProperty("a").GetString()!),
                GetDecimal(balance, "f"),
                GetDecimal(balance, "l")));
        }

        return AccountUpdateEvent.Create(GetInstant(root, "E"), GetInstant(root, "u"), balances);
    }

    private static OrderUpdateEvent MapOrderUpdate(JsonElement root)
    {
        string? commissionAssetRaw = root.GetProperty("N").ValueKind == JsonValueKind.Null ? null : root.GetProperty("N").GetString();

        return OrderUpdateEvent.Create(
            GetInstant(root, "E"),
            Symbol.Create(root.GetProperty("s").GetString()!),
            root.GetProperty("c").GetString()!,
            string.Equals(root.GetProperty("S").GetString(), "BUY", StringComparison.OrdinalIgnoreCase) ? TradeSide.Buy : TradeSide.Sell,
            ExchangeOrderType.Create(root.GetProperty("o").GetString()!),
            ExchangeOrderStatus.Create(root.GetProperty("X").GetString()!),
            root.GetProperty("x").GetString()!,
            GetDecimal(root, "p"),
            GetDecimal(root, "q"),
            GetDecimal(root, "l"),
            GetDecimal(root, "z"),
            GetDecimal(root, "L"),
            root.GetProperty("i").GetInt64(),
            GetDecimal(root, "n"),
            commissionAssetRaw is null ? null : Asset.Create(commissionAssetRaw),
            GetInstant(root, "T"));
    }

    private static BalanceUpdateEvent MapBalanceUpdate(JsonElement root) => BalanceUpdateEvent.Create(
        GetInstant(root, "E"),
        Asset.Create(root.GetProperty("a").GetString()!),
        GetDecimal(root, "d"),
        GetInstant(root, "T"));

    private static decimal GetDecimal(JsonElement element, string propertyName) =>
        decimal.Parse(element.GetProperty(propertyName).GetString()!, CultureInfo.InvariantCulture);

    private static Instant GetInstant(JsonElement element, string propertyName) =>
        Instant.FromUtc(DateTimeOffset.FromUnixTimeMilliseconds(element.GetProperty(propertyName).GetInt64()));
}
