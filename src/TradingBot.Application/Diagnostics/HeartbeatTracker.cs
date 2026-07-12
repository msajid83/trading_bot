using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Diagnostics;

/// <summary>
/// Records the timestamp of the Worker's most recent heartbeat tick and answers liveness queries
/// against it. A plain lock (not a lock-free structure) is deliberate: this is written once a
/// second at most and read on-demand by IPC requests, far below any contention threshold that
/// would justify more complex synchronization.
/// </summary>
public sealed class HeartbeatTracker
{
    private readonly Lock _lock = new();
    private Instant? _lastHeartbeatAtUtc;

    public void RecordHeartbeat(Instant at)
    {
        lock (_lock)
        {
            _lastHeartbeatAtUtc = at;
        }
    }

    public LivenessStatus GetLiveness(Instant now, TimeSpan staleAfter)
    {
        Instant? last;

        lock (_lock)
        {
            last = _lastHeartbeatAtUtc;
        }

        return LivenessStatus.Evaluate(last, now, staleAfter);
    }
}
