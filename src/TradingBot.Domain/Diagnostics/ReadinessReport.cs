using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Diagnostics;

/// <summary>The aggregate result of every registered readiness check. "Ready" (fit to accept
/// real work) is a stricter question than "alive" (the process is running at all,
/// see <see cref="LivenessStatus"/>) — a process can be live but not ready, e.g. while the
/// database is briefly unreachable.</summary>
public sealed record ReadinessReport
{
    private ReadinessReport(ReadinessStatus overallStatus, IReadOnlyList<ReadinessCheckResult> checks, Instant generatedAtUtc)
    {
        OverallStatus = overallStatus;
        Checks = checks;
        GeneratedAtUtc = generatedAtUtc;
    }

    public ReadinessStatus OverallStatus { get; }

    public IReadOnlyList<ReadinessCheckResult> Checks { get; }

    public Instant GeneratedAtUtc { get; }

    /// <summary>Ready means every check is Healthy — a system with zero checks registered is
    /// vacuously Healthy, not an error, since "no dependencies declared" is itself a valid
    /// (if unusual) configuration.</summary>
    public bool IsReady => OverallStatus == ReadinessStatus.Healthy;

    public static ReadinessReport Create(IReadOnlyList<ReadinessCheckResult> checks, Instant generatedAtUtc)
    {
        Guard.AgainstNull(checks, nameof(checks));

        ReadinessStatus overall = ReadinessStatus.Healthy;

        foreach (ReadinessCheckResult check in checks)
        {
            if (check.Status == ReadinessStatus.Unhealthy)
            {
                overall = ReadinessStatus.Unhealthy;
                break;
            }

            if (check.Status == ReadinessStatus.Degraded && overall == ReadinessStatus.Healthy)
            {
                overall = ReadinessStatus.Degraded;
            }
        }

        return new ReadinessReport(overall, checks, generatedAtUtc);
    }
}
