using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Exchange;

/// <summary>All <c>X-MBX-*</c> rate-limit headers observed on a single Binance REST response,
/// captured together so a consumer sees exactly what one response reported rather than a
/// merged/stale view.</summary>
public sealed record RateLimitUsageSnapshot
{
    private RateLimitUsageSnapshot(IReadOnlyList<RateLimitHeaderReading> readings, Instant observedAtUtc)
    {
        Readings = readings;
        ObservedAtUtc = observedAtUtc;
    }

    public IReadOnlyList<RateLimitHeaderReading> Readings { get; }

    public Instant ObservedAtUtc { get; }

    public static RateLimitUsageSnapshot Create(IReadOnlyList<RateLimitHeaderReading> readings, Instant observedAtUtc)
    {
        Guard.AgainstNull(readings, nameof(readings));
        return new RateLimitUsageSnapshot(readings, observedAtUtc);
    }
}
