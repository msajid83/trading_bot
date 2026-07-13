using TradingBot.Domain.Orders;
using TradingBot.Domain.Positions;

namespace TradingBot.Application.TradeControl;

/// <summary>
/// What <see cref="TradeControlService.TriggerEmergencyStopAsync"/> actually managed to do.
/// One order or position failing to cancel/close must never prevent the rest from being
/// attempted — capital preservation means doing everything possible, not stopping at the first
/// failure — so every order/position is always attempted and both outcomes are reported
/// together rather than the whole operation throwing on the first failure.
/// </summary>
public sealed record EmergencyStopResult(
    IReadOnlyList<Order> CancelledOrders,
    IReadOnlyList<(Order Order, string Error)> CancelFailures,
    IReadOnlyList<Order> ClosingOrders,
    IReadOnlyList<(Position Position, string Error)> CloseFailures);
