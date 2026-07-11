using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Orders;

/// <summary>
/// Thrown when recording a fill would cause an order's cumulative filled quantity to exceed
/// its requested quantity. This must never happen in a correctly-reconciled system; raising a
/// hard exception here (rather than silently clamping) is deliberate fail-closed behavior so a
/// reconciliation bug surfaces immediately instead of corrupting position/PnL data.
/// </summary>
public sealed class OrderOverfillException : DomainException
{
    public OrderOverfillException(OrderId orderId, decimal requestedQuantity, decimal attemptedFilledQuantity)
        : base(
            $"Order {orderId} would be overfilled: requested {requestedQuantity}, " +
            $"attempted cumulative fill {attemptedFilledQuantity}.")
    {
        OrderId = orderId;
        RequestedQuantity = requestedQuantity;
        AttemptedFilledQuantity = attemptedFilledQuantity;
    }

    public OrderId OrderId { get; }

    public decimal RequestedQuantity { get; }

    public decimal AttemptedFilledQuantity { get; }
}
