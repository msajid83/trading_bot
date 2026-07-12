using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Diagnostics;

/// <summary>Whether the process's own heartbeat loop is still ticking — a liveness probe answers
/// "is anything progressing at all", independent of whether external dependencies (database,
/// disk) are currently reachable (see <see cref="ReadinessReport"/>). A process that stops
/// ticking without crashing (deadlock, unhandled loop exit) is exactly what this catches.</summary>
public sealed record LivenessStatus
{
    private LivenessStatus(bool isLive, Instant? lastHeartbeatAtUtc, Instant checkedAtUtc, string detail)
    {
        IsLive = isLive;
        LastHeartbeatAtUtc = lastHeartbeatAtUtc;
        CheckedAtUtc = checkedAtUtc;
        Detail = detail;
    }

    public bool IsLive { get; }

    public Instant? LastHeartbeatAtUtc { get; }

    public Instant CheckedAtUtc { get; }

    public string Detail { get; }

    /// <summary>No heartbeat recorded yet (e.g. queried during startup, before the first tick) is
    /// reported as not live — an absent heartbeat can never be treated as "recent enough".</summary>
    public static LivenessStatus Evaluate(Instant? lastHeartbeatAtUtc, Instant now, TimeSpan staleAfter)
    {
        if (lastHeartbeatAtUtc is not { } last)
        {
            return new LivenessStatus(false, null, now, "No heartbeat recorded yet.");
        }

        TimeSpan sinceLastHeartbeat = now.Value - last.Value;

        return sinceLastHeartbeat <= staleAfter
            ? new LivenessStatus(true, last, now, $"Last heartbeat {sinceLastHeartbeat.TotalSeconds:0.###}s ago.")
            : new LivenessStatus(false, last, now, $"Last heartbeat {sinceLastHeartbeat.TotalSeconds:0.###}s ago, exceeds {staleAfter.TotalSeconds:0.###}s threshold.");
    }
}
