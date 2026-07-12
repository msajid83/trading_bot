using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Exchange;

/// <summary>
/// A symbol's trading status as reported by the exchange (e.g. "TRADING", "BREAK", "HALT").
/// Wrapped as a validated string rather than a closed C# enum — the exchange can introduce new
/// status values, and a hard enum would throw on deserializing one this codebase doesn't yet
/// know about; "no hard-coded exchange filters" applies equally to status vocabulary.
/// </summary>
public readonly record struct SymbolTradingStatus
{
    public static readonly SymbolTradingStatus Trading = new("TRADING");

    private SymbolTradingStatus(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static SymbolTradingStatus Create(string value)
    {
        Guard.AgainstNullOrWhiteSpace(value, nameof(value));
        return new SymbolTradingStatus(value.Trim().ToUpperInvariant());
    }

    /// <summary>Only "TRADING" permits order placement; every other status (BREAK, HALT,
    /// PRE_TRADING, POST_TRADING, END_OF_DAY, AUCTION_MATCH, and any future value) does not.</summary>
    public bool IsTradable => Value == Trading.Value;

    public override string ToString() => Value;
}
