using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Signals;

/// <summary>
/// A single normalized observation from a signal source — the common shape every technical
/// indicator, price-action pattern, or microstructure metric maps its own output into before it
/// can be scored alongside every other source. <see cref="Score"/> is direction and magnitude
/// combined into one value in [-1, 1] (negative bearish, positive bullish, 0 neutral); see
/// <see cref="SignalNormalization"/> for mapping an arbitrary raw indicator value into that range.
/// <see cref="Rationale"/> is a human-readable explanation ("RSI is 82.3, above the overbought
/// threshold of 70") — the per-signal half of this stage's explainability requirement,
/// complementing <see cref="SignalContribution"/>'s per-signal breakdown of the composite result.
/// </summary>
public sealed record SignalReading
{
    private SignalReading(
        SignalSourceId sourceId, decimal score, Percentage confidence, Instant observedAtUtc, string rationale,
        bool isInvalidated, string? invalidationReason)
    {
        SourceId = sourceId;
        Score = score;
        Confidence = confidence;
        ObservedAtUtc = observedAtUtc;
        Rationale = rationale;
        IsInvalidated = isInvalidated;
        InvalidationReason = invalidationReason;
    }

    public SignalSourceId SourceId { get; }

    public decimal Score { get; }

    public Percentage Confidence { get; }

    public Instant ObservedAtUtc { get; }

    public string Rationale { get; }

    public bool IsInvalidated { get; }

    public string? InvalidationReason { get; }

    public static SignalReading Create(SignalSourceId sourceId, decimal score, Percentage confidence, Instant observedAtUtc, string rationale)
    {
        Guard.AgainstOutOfRange(score, -1m, 1m, nameof(score));
        Guard.AgainstNullOrWhiteSpace(rationale, nameof(rationale));

        return new SignalReading(sourceId, score, confidence, observedAtUtc, rationale, isInvalidated: false, invalidationReason: null);
    }

    /// <summary>
    /// Marks this reading invalidated — a new, later fact (e.g. the swing that produced it has
    /// since broken) makes it untrustworthy regardless of how recently it was observed.
    /// Invalidation is therefore distinct from freshness (<see cref="SignalFreshnessEvaluator"/>):
    /// a signal can be simultaneously fresh (just observed) and invalidated (already known wrong).
    /// This type doesn't decide *when* a reading becomes invalid — that's the responsibility of
    /// whatever tracks the underlying condition; this method just records that decision once made.
    /// </summary>
    public SignalReading WithInvalidation(string reason)
    {
        Guard.AgainstNullOrWhiteSpace(reason, nameof(reason));

        return new SignalReading(SourceId, Score, Confidence, ObservedAtUtc, Rationale, isInvalidated: true, invalidationReason: reason);
    }
}
