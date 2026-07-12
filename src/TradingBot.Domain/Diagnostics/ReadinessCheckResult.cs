using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Diagnostics;

/// <summary>The outcome of a single named readiness check (e.g. "Database", "DiskSpace") at a
/// point in time — never thrown for a failed dependency, since "the database is unreachable" is
/// an expected, reportable condition for a readiness probe, not an exceptional one.</summary>
public sealed record ReadinessCheckResult
{
    private ReadinessCheckResult(string name, ReadinessStatus status, string detail, Instant checkedAtUtc)
    {
        Name = name;
        Status = status;
        Detail = detail;
        CheckedAtUtc = checkedAtUtc;
    }

    public string Name { get; }

    public ReadinessStatus Status { get; }

    public string Detail { get; }

    public Instant CheckedAtUtc { get; }

    public static ReadinessCheckResult Create(string name, ReadinessStatus status, string detail, Instant checkedAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(name, nameof(name));
        Guard.AgainstNullOrWhiteSpace(detail, nameof(detail));
        return new ReadinessCheckResult(name, status, detail, checkedAtUtc);
    }
}
