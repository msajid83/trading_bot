using TradingBot.Domain.Orders;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.TradeControl;

/// <summary>A risk-approved <see cref="TradeIntent"/> held in <see cref="TradeApprovalQueue"/>
/// pending operator sign-off in <c>OperatingMode.LiveManual</c>, together with the order
/// parameters <see cref="TradeControlService.ApproveAndSubmitAsync"/> needs to actually submit it
/// once approved — captured at enqueue time so approval never has to re-derive them.</summary>
public sealed record PendingApproval(
    TradeIntent Intent, OrderType Type, TimeInForce TimeInForce, Quantity Quantity, Price? LimitPrice, Instant EnqueuedAtUtc);
