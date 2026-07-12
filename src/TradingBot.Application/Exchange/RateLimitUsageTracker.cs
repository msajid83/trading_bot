using TradingBot.Domain.Exchange;

namespace TradingBot.Application.Exchange;

/// <summary>Holds the most recently observed <see cref="RateLimitUsageSnapshot"/> from any
/// Binance REST response, so other components (future readiness checks, diagnostics) can read
/// current rate-limit usage without needing to make a request themselves. Same holder pattern as
/// <c>TradingBot.Application.Diagnostics.ResourceSnapshotTracker</c> (stage 07).</summary>
public sealed class RateLimitUsageTracker
{
    private readonly Lock _lock = new();
    private RateLimitUsageSnapshot? _latest;

    public void Update(RateLimitUsageSnapshot snapshot)
    {
        lock (_lock)
        {
            _latest = snapshot;
        }
    }

    public RateLimitUsageSnapshot? Latest
    {
        get
        {
            lock (_lock)
            {
                return _latest;
            }
        }
    }
}
