using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.PositionManagement;

/// <summary>
/// Configuration for a trailing stop: once price has moved favorably from entry by at least
/// <see cref="ActivationThreshold"/>, the protective stop trails <see cref="TrailDistance"/>
/// behind the best (highest for a long, lowest for a short) price seen since entry —
/// <see cref="ProtectiveExitTracker"/> is the only place this is ever allowed to move the stop
/// backward, which it never does: a trailing update is applied only when it would tighten the
/// stop.
/// </summary>
public sealed record TrailingStopConfig
{
    private TrailingStopConfig(Percentage activationThreshold, Percentage trailDistance)
    {
        ActivationThreshold = activationThreshold;
        TrailDistance = trailDistance;
    }

    public Percentage ActivationThreshold { get; }

    public Percentage TrailDistance { get; }

    public static TrailingStopConfig Create(Percentage activationThreshold, Percentage trailDistance)
    {
        if (trailDistance.Value <= 0m)
        {
            throw new ArgumentException("trailDistance must be strictly positive.", nameof(trailDistance));
        }

        return new TrailingStopConfig(activationThreshold, trailDistance);
    }
}
