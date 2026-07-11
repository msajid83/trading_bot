namespace TradingBot.Domain.Orders;

/// <summary>
/// Lifecycle of an <see cref="Order"/> from local creation through exchange acknowledgement,
/// fills, and terminal disposition. Every transition must be reconcilable against exchange
/// state (non-negotiable rule: "every order submission must be idempotent and reconcilable"),
/// which is why <see cref="PendingSubmission"/> and <see cref="Failed"/> exist as distinct
/// states — a submission that failed before the exchange ever saw it must never be confused
/// with one that was submitted and then rejected.
/// </summary>
public enum OrderState
{
    /// <summary>Created locally, not yet sent to the exchange.</summary>
    PendingSubmission,

    /// <summary>Sent to the exchange; acknowledgement not yet received.</summary>
    Submitted,

    /// <summary>Exchange acknowledged and accepted the order.</summary>
    Accepted,

    /// <summary>At least one fill received; quantity remaining.</summary>
    PartiallyFilled,

    /// <summary>Fully filled. Terminal.</summary>
    Filled,

    /// <summary>A cancel request has been sent; awaiting exchange confirmation.</summary>
    CancelRequested,

    /// <summary>Canceled before being fully filled. Terminal.</summary>
    Cancelled,

    /// <summary>Exchange rejected the order. Terminal.</summary>
    Rejected,

    /// <summary>Time-in-force expired (e.g. IOC/FOK not fully filled). Terminal.</summary>
    Expired,

    /// <summary>Submission never reached the exchange (network/client failure). Terminal —
    /// distinct from <see cref="Rejected"/> because the exchange never saw this order, so no
    /// reconciliation against exchange state is possible or necessary.</summary>
    Failed,
}
