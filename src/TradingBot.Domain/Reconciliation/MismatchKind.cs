namespace TradingBot.Domain.Reconciliation;

/// <summary>The category of discrepancy a <see cref="ReconciliationMismatch"/> reports.</summary>
public enum MismatchKind
{
    /// <summary>A local, non-terminal order has no matching record on the exchange at all — the
    /// local state is orphaned.</summary>
    MissingExchangeOrder,

    /// <summary>An exchange order/fill has no matching local order — external/manual trade
    /// detection.</summary>
    MissingLocalOrder,

    /// <summary>The exchange reports a terminal status for an order the local record still shows
    /// as in-flight (e.g. exchange says Filled, local still says Accepted).</summary>
    OrderStateMismatch,

    /// <summary>The exchange's executed quantity for an order differs from the local record's —
    /// a fill this platform never recorded, typically from a dropped user-data-stream message.</summary>
    OrderQuantityMismatch,

    /// <summary>An expected balance (from local bookkeeping) differs from the exchange-reported
    /// balance beyond tolerance.</summary>
    BalanceMismatch,
}
