namespace TradingBot.Domain.Positions;

/// <summary>Strongly-typed identifier for a <see cref="Position"/>.</summary>
public readonly record struct PositionId(Guid Value)
{
    public static PositionId NewId() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
