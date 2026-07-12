using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Account;

/// <summary>An order's type as reported by Binance for historical/current orders (e.g. "LIMIT",
/// "STOP_LOSS_LIMIT"). Validated but open — Binance's order-type vocabulary for read-back
/// historical data is wider than <c>Orders.OrderType</c> (which this platform's own order
/// construction deliberately keeps to a small, fully-supported set); forcing exchange-reported
/// history through that narrower enum would throw on a type this codebase doesn't yet place
/// orders with itself but the exchange (or another tool on the same account) can still report.</summary>
public readonly record struct ExchangeOrderType
{
    private ExchangeOrderType(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static ExchangeOrderType Create(string value)
    {
        Guard.AgainstNullOrWhiteSpace(value, nameof(value));
        return new ExchangeOrderType(value.Trim().ToUpperInvariant());
    }

    public override string ToString() => Value;
}
