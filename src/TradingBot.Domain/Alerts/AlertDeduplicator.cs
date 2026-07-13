using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Alerts;

/// <summary>
/// Suppresses a repeated <see cref="Alert"/> about the same underlying condition
/// (<see cref="Alert.DedupeKey"/>) from being delivered again within a configurable window of
/// the last time it was allowed through — a circuit breaker or risk check that keeps re-firing
/// every evaluation tick must not spam an operator's phone once a minute for an hour. This is a
/// deliberately different mechanism from
/// <c>Application.Account.UserDataEventDeduplicator</c>'s exact-structural-equality dedup (which
/// answers "have I seen this exact event before, ever, within a bounded count"): here, the same
/// condition recurring is expected and the question is purely "has enough time passed since I
/// last let this exact condition through."
/// </summary>
public sealed class AlertDeduplicator
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Instant> _lastAllowedAtUtc = [];

    /// <summary>Returns <see langword="true"/> and records <paramref name="now"/> as the new
    /// "last allowed" time if <paramref name="alert"/>'s <see cref="Alert.DedupeKey"/> has not
    /// been allowed through within <paramref name="suppressWindow"/>; otherwise returns
    /// <see langword="false"/> without updating any state.</summary>
    public bool ShouldSend(Alert alert, Instant now, TimeSpan suppressWindow)
    {
        Guard.AgainstNull(alert, nameof(alert));

        lock (_lock)
        {
            if (_lastAllowedAtUtc.TryGetValue(alert.DedupeKey, out Instant lastAllowed)
                && now.Value - lastAllowed.Value < suppressWindow)
            {
                return false;
            }

            _lastAllowedAtUtc[alert.DedupeKey] = now;
            return true;
        }
    }
}
