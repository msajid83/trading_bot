namespace TradingBot.Domain.Alerts;

/// <summary>Opaque identifier for one <see cref="Alert"/> instance — distinct from
/// <see cref="Alert.DedupeKey"/>, which identifies the underlying condition, not one specific
/// occurrence of it.</summary>
public readonly record struct AlertId(Guid Value)
{
    public static AlertId NewId() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
