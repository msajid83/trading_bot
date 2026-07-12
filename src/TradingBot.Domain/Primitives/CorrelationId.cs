namespace TradingBot.Domain.Primitives;

/// <summary>
/// Identifies one bounded unit of work — a single IPC health request/response pair, a single bot
/// state transition — across log lines that would otherwise be indistinguishable from any other
/// occurrence of the same message template. Wrapping <see cref="Guid"/> gives every call site a
/// strongly typed contract instead of a bare <see cref="Guid"/> that could be confused with any
/// other identifier in scope.
/// </summary>
public readonly record struct CorrelationId
{
    private CorrelationId(Guid value)
    {
        Value = value;
    }

    public Guid Value { get; }

    /// <summary>A fresh, random correlation ID for a new unit of work.</summary>
    public static CorrelationId New() => new(Guid.NewGuid());

    /// <summary>Wraps an existing <see cref="Guid"/> — e.g. one received from an IPC caller and
    /// echoed back rather than replaced, so the caller's own correlation ID survives the round
    /// trip.</summary>
    public static CorrelationId From(Guid value)
    {
        Guard.AgainstEmptyGuid(value, nameof(value));
        return new CorrelationId(value);
    }

    public static bool TryParse(string? text, out CorrelationId correlationId)
    {
        if (Guid.TryParse(text, out Guid parsed) && parsed != Guid.Empty)
        {
            correlationId = new CorrelationId(parsed);
            return true;
        }

        correlationId = default;
        return false;
    }

    public override string ToString() => Value.ToString("D");
}
