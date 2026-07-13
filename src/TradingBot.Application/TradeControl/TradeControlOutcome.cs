using TradingBot.Domain.Orders;
using TradingBot.Domain.TradeIntents;

namespace TradingBot.Application.TradeControl;

/// <summary>The result of <see cref="TradeControlService.SubmitOrQueueAsync"/> — either the
/// order was submitted immediately (<c>OperatingMode.LiveAutonomous</c>) or the intent is now
/// waiting in <see cref="TradeApprovalQueue"/> for operator sign-off
/// (<c>OperatingMode.LiveManual</c>). Exactly one of the two properties is set.</summary>
public sealed record TradeControlOutcome
{
    private TradeControlOutcome(Order? submittedOrder, TradeIntent? pendingApprovalIntent)
    {
        SubmittedOrder = submittedOrder;
        PendingApprovalIntent = pendingApprovalIntent;
    }

    public Order? SubmittedOrder { get; }

    public TradeIntent? PendingApprovalIntent { get; }

    public bool IsPendingApproval => PendingApprovalIntent is not null;

    public static TradeControlOutcome Submitted(Order order) => new(order, null);

    public static TradeControlOutcome PendingApproval(TradeIntent intent) => new(null, intent);
}
