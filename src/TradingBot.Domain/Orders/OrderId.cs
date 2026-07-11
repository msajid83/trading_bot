namespace TradingBot.Domain.Orders;

/// <summary>Strongly-typed identifier for an <see cref="Order"/>. Distinct from
/// <see cref="ValueObjects.ClientOrderId"/>, which is the idempotency key sent to the
/// exchange; this is the internal domain identity.</summary>
public readonly record struct OrderId(Guid Value)
{
    public static OrderId NewId() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
