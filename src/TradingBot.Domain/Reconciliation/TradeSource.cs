namespace TradingBot.Domain.Reconciliation;

/// <summary>Whether an exchange-reported order/trade traces back to a local <c>Orders.Order</c>
/// this platform itself submitted, or was found with no local record at all — the "external/manual
/// trade detection" stage 27's objective names.</summary>
public enum TradeSource
{
    /// <summary>Traced back to a local order this platform submitted.</summary>
    Platform,

    /// <summary>No local order matches this exchange record — placed manually by the operator, or
    /// by another tool against the same account.</summary>
    External,
}
