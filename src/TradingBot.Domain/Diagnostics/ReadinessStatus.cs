namespace TradingBot.Domain.Diagnostics;

/// <summary>The outcome of one readiness check, or the aggregate of many. Ordered worst-to-best
/// is deliberately not the declaration order — <see cref="ReadinessReport.Create"/> compares
/// against explicit named values, never enum ordinal, so reordering this enum can never silently
/// change which status "wins" when aggregating.</summary>
public enum ReadinessStatus
{
    Healthy,
    Degraded,
    Unhealthy,
}
