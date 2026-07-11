namespace TradingBot.Domain.Orders;

/// <summary>Strongly-typed identifier for a <see cref="Fill"/>.</summary>
public readonly record struct FillId(Guid Value)
{
    public static FillId NewId() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
