using TradingBot.Domain.Primitives;
using TradingBot.Domain.TradeIntents;

namespace TradingBot.Application.TradeControl;

/// <summary>
/// Holds risk-approved <see cref="TradeIntent"/>s pending operator sign-off in
/// <c>OperatingMode.LiveManual</c> — a stateful, lock-guarded in-memory tracker, the same shape
/// <c>PositionManagement.ProtectiveExitTracker</c> and <c>PaperTrading.PaperTradingEngine</c>
/// already established for state that must survive across repeated calls. Durable persistence
/// (surviving a Service restart) is a future stage's concern, the same limitation
/// <c>Configuration.PolicyEngine</c>'s own history already carries.
/// </summary>
// CA1711 (type name ends in "Queue") is a false positive here: this is not a System.Collections
// queue-implementing type susceptible to the confusion the rule targets, and "Queue" is the
// clearest, most standard term for "items waiting for operator approval" (the same suppression
// TradingBot.Domain.Security.Permission already applies to its own CA1711 false positive).
#pragma warning disable CA1711
public sealed class TradeApprovalQueue
{
    private readonly Lock _lock = new();
    private readonly Dictionary<TradeIntentId, PendingApproval> _pending = [];

    /// <summary><paramref name="approval"/>'s intent must already be
    /// <see cref="TradeIntentState.Approved"/> (risk-approved) — this queue holds intents
    /// awaiting operator approval, not ones still awaiting the risk engine.</summary>
    public void Enqueue(PendingApproval approval)
    {
        Guard.AgainstNull(approval, nameof(approval));

        if (approval.Intent.State != TradeIntentState.Approved)
        {
            throw new InvalidOperationException(
                $"Cannot queue intent {approval.Intent.Id} for operator approval: state is {approval.Intent.State}, not Approved.");
        }

        lock (_lock)
        {
            _pending[approval.Intent.Id] = approval;
        }
    }

    public IReadOnlyList<TradeIntent> GetPendingIntents()
    {
        lock (_lock)
        {
            return [.. _pending.Values.Select(p => p.Intent)];
        }
    }

    /// <summary>Removes and returns the pending approval for <paramref name="id"/> — the sole
    /// path by which an entry leaves this queue, whether it is about to be submitted or
    /// rejected.</summary>
    public PendingApproval Dequeue(TradeIntentId id)
    {
        lock (_lock)
        {
            if (!_pending.Remove(id, out PendingApproval? approval))
            {
                throw new KeyNotFoundException($"No pending approval for trade intent {id.Value}.");
            }

            return approval;
        }
    }
}
#pragma warning restore CA1711
