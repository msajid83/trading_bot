using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Configuration;

/// <summary>A monotonically increasing version number for applied trading policy snapshots.
/// Versions are never reused or decremented, including by rollback (see
/// <see cref="ConfigurationChangeRecord"/>), so the version history is a reliable audit
/// timeline.</summary>
public readonly record struct ConfigurationVersion : IComparable<ConfigurationVersion>
{
    private ConfigurationVersion(int value)
    {
        Value = value;
    }

    public int Value { get; }

    public static ConfigurationVersion Initial { get; } = new(1);

    public static ConfigurationVersion FromValue(int value)
    {
        Guard.AgainstNegativeOrZero(value, nameof(value));
        return new ConfigurationVersion(value);
    }

    public ConfigurationVersion Next() => new(Value + 1);

    public int CompareTo(ConfigurationVersion other) => Value.CompareTo(other.Value);

    public static bool operator <(ConfigurationVersion left, ConfigurationVersion right) => left.CompareTo(right) < 0;

    public static bool operator <=(ConfigurationVersion left, ConfigurationVersion right) => left.CompareTo(right) <= 0;

    public static bool operator >(ConfigurationVersion left, ConfigurationVersion right) => left.CompareTo(right) > 0;

    public static bool operator >=(ConfigurationVersion left, ConfigurationVersion right) => left.CompareTo(right) >= 0;

    public override string ToString() => $"v{Value}";
}
