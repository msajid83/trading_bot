namespace TradingBot.Domain.TradeIntents;

/// <summary>Strongly-typed identifier for a <see cref="TradeIntent"/>.</summary>
public readonly record struct TradeIntentId(Guid Value)
{
    public static TradeIntentId NewId() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
