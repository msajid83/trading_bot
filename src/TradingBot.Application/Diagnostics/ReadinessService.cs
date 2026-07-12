using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Diagnostics;

/// <summary>
/// Runs every registered <see cref="IReadinessCheck"/> and aggregates the results into one
/// <see cref="ReadinessReport"/>. A check that throws despite its contract is still converted
/// into an Unhealthy result rather than propagating — "missing, stale, conflicting or delayed
/// data must fail closed" (the master prompt's non-negotiable safety rule) applies to readiness
/// probing itself: a broken check must report the system as not-ready, never crash the probe
/// and leave the caller with no answer at all.
/// </summary>
public sealed class ReadinessService(IEnumerable<IReadinessCheck> checks, TimeProvider timeProvider)
{
    public async Task<ReadinessReport> GetReadinessAsync(CancellationToken cancellationToken)
    {
        Instant now = Instant.FromUtc(timeProvider.GetUtcNow());
        var results = new List<ReadinessCheckResult>();

        foreach (IReadinessCheck check in checks)
        {
            results.Add(await RunSafelyAsync(check, now, cancellationToken).ConfigureAwait(false));
        }

        return ReadinessReport.Create(results, now);
    }

    private static async Task<ReadinessCheckResult> RunSafelyAsync(
        IReadinessCheck check, Instant now, CancellationToken cancellationToken)
    {
        try
        {
            return await check.CheckAsync(now, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return ReadinessCheckResult.Create(
                check.GetType().Name, ReadinessStatus.Unhealthy, $"Check threw: {ex.Message}", now);
        }
    }
}
