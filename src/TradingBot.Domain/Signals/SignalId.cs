namespace TradingBot.Domain.Signals;

/// <summary>Strongly-typed identifier for a <see cref="Signal"/>, preventing accidental mixups
/// with other entities' <see cref="Guid"/> identifiers at compile time.</summary>
public readonly record struct SignalId(Guid Value)
{
    public static SignalId NewId() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
