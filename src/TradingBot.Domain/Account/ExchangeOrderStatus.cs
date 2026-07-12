using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Account;

/// <summary>An order's status as reported by Binance (e.g. "NEW", "FILLED", "CANCELED") for
/// historical/current orders read from the exchange. Validated but open, like
/// <c>Exchange.SymbolTradingStatus</c> — this describes exchange-reported data this platform did
/// not necessarily create (an order placed by another tool against the same account, for
/// instance), so it must not be forced into a closed vocabulary this codebase controls.</summary>
public readonly record struct ExchangeOrderStatus
{
    public static readonly ExchangeOrderStatus New = new("NEW");
    public static readonly ExchangeOrderStatus PartiallyFilled = new("PARTIALLY_FILLED");
    public static readonly ExchangeOrderStatus Filled = new("FILLED");
    public static readonly ExchangeOrderStatus Canceled = new("CANCELED");
    public static readonly ExchangeOrderStatus PendingCancel = new("PENDING_CANCEL");
    public static readonly ExchangeOrderStatus Rejected = new("REJECTED");
    public static readonly ExchangeOrderStatus Expired = new("EXPIRED");

    private static readonly HashSet<string> TerminalValues =
    [
        Filled.Value, Canceled.Value, Rejected.Value, Expired.Value, "EXPIRED_IN_MATCH",
    ];

    private ExchangeOrderStatus(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static ExchangeOrderStatus Create(string value)
    {
        Guard.AgainstNullOrWhiteSpace(value, nameof(value));
        return new ExchangeOrderStatus(value.Trim().ToUpperInvariant());
    }

    /// <summary>Whether this order can never change state again — filled, canceled, rejected, or
    /// expired. An unrecognized future status is conservatively treated as non-terminal, since
    /// assuming "done" about a status this codebase doesn't understand yet is the riskier
    /// direction to guess wrong in.</summary>
    public bool IsTerminal => TerminalValues.Contains(Value);

    public override string ToString() => Value;
}
