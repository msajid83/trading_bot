using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Diagnostics;

/// <summary>One named dependency a readiness probe verifies (database connectivity, disk space,
/// ...). Implementations must never throw — an unreachable dependency is exactly the condition
/// this exists to report, not an exceptional one — so <see cref="ReadinessService"/> can compose
/// many checks without one misbehaving implementation aborting the whole report.</summary>
public interface IReadinessCheck
{
    public Task<ReadinessCheckResult> CheckAsync(Instant now, CancellationToken cancellationToken);
}
