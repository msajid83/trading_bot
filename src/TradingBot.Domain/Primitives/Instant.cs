namespace TradingBot.Domain.Primitives;

/// <summary>
/// A point in time, always UTC. The domain layer never reads the system clock itself (see
/// docs_governance/04_Coding_Standards.md and the master prompt's "no direct system clock
/// usage" rule); callers resolve the current time via <see cref="TimeProvider"/> at the
/// Application/Infrastructure boundary and pass it in explicitly. Wrapping
/// <see cref="DateTimeOffset"/> here gives every "when did this happen" field in the domain a
/// single, testable enforcement point for the "UTC internally" rule instead of relying on
/// convention at every call site.
/// </summary>
public readonly record struct Instant : IComparable<Instant>
{
    private Instant(DateTimeOffset value)
    {
        Value = value;
    }

    public DateTimeOffset Value { get; }

    public static Instant FromUtc(DateTimeOffset value)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException(
                $"Instant requires a UTC DateTimeOffset (offset zero); received offset {value.Offset}.",
                nameof(value));
        }

        return new Instant(value);
    }

    public int CompareTo(Instant other) => Value.CompareTo(other.Value);

    public static bool operator <(Instant left, Instant right) => left.CompareTo(right) < 0;

    public static bool operator >(Instant left, Instant right) => left.CompareTo(right) > 0;

    public static bool operator <=(Instant left, Instant right) => left.CompareTo(right) <= 0;

    public static bool operator >=(Instant left, Instant right) => left.CompareTo(right) >= 0;

    public override string ToString() => Value.ToString("O");
}
