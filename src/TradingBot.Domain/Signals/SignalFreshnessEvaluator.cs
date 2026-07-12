using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Signals;

/// <summary>Whether a reading is still recent enough, and not otherwise invalidated, to be
/// trusted. Age-based staleness and explicit invalidation are independent gates: a reading fails
/// this check for either reason.</summary>
public static class SignalFreshnessEvaluator
{
    public static bool IsFresh(SignalReading reading, Instant nowUtc, TimeSpan maxAge)
    {
        Guard.AgainstNull(reading, nameof(reading));

        if (reading.IsInvalidated)
        {
            return false;
        }

        return nowUtc.Value - reading.ObservedAtUtc.Value <= maxAge;
    }
}
