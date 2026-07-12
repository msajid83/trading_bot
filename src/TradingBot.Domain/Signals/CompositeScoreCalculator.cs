using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Signals;

/// <summary>
/// Combines a set of <see cref="SignalReading"/>s into one explainable <see cref="CompositeScore"/>.
/// A reading is excluded — contributing nothing to the result, but still reported in
/// <see cref="CompositeScore.Contributions"/> with a stated reason — if it is invalidated, stale
/// (older than the given max age), or from a source the given source-definitions snapshot doesn't
/// recognize (an unregistered source is treated as untrusted, not silently included). Each
/// eligible reading's effective weight is its resolved
/// weight (a <see cref="SignalWeightProfile"/> override, or the source's registered default)
/// multiplied by its own confidence — a low-confidence reading counts for less even at full
/// configured weight. The composite value is the confidence-and-weight-weighted average of every
/// eligible reading's score; always returned, never <see langword="null"/> — "neutral, and here is
/// why" is itself useful information, visible via an empty or all-excluded contributions list.
/// </summary>
public static class CompositeScoreCalculator
{
    public static CompositeScore Calculate(
        IReadOnlyList<SignalReading> readings,
        IReadOnlyDictionary<SignalSourceId, SignalSourceDefinition> definitions,
        SignalWeightProfile weightProfile,
        Instant nowUtc,
        TimeSpan maxAge,
        decimal neutralThreshold = 0.1m)
    {
        Guard.AgainstNull(readings, nameof(readings));
        Guard.AgainstNull(definitions, nameof(definitions));
        Guard.AgainstNull(weightProfile, nameof(weightProfile));
        Guard.AgainstOutOfRange(neutralThreshold, 0m, 1m, nameof(neutralThreshold));

        if (maxAge <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(maxAge), maxAge, "Value must be strictly positive.");
        }

        List<SignalContribution> contributions = [];
        decimal weightedSum = 0m;
        decimal totalEffectiveWeight = 0m;

        foreach (SignalReading reading in readings)
        {
            if (reading.IsInvalidated)
            {
                string reason = reading.InvalidationReason is { } explicitReason
                    ? $"Signal reading has been invalidated: {explicitReason}"
                    : "Signal reading has been invalidated.";
                contributions.Add(SignalContribution.ExcludedContribution(reading.SourceId, reading.Score, reading.Confidence.Value, reason));
                continue;
            }

            TimeSpan age = nowUtc.Value - reading.ObservedAtUtc.Value;
            if (age > maxAge)
            {
                contributions.Add(SignalContribution.ExcludedContribution(
                    reading.SourceId, reading.Score, reading.Confidence.Value,
                    $"Signal reading is stale (age {age} exceeds max age {maxAge})."));
                continue;
            }

            if (!definitions.TryGetValue(reading.SourceId, out SignalSourceDefinition? definition))
            {
                contributions.Add(SignalContribution.ExcludedContribution(
                    reading.SourceId, reading.Score, reading.Confidence.Value, "Signal source is not registered."));
                continue;
            }

            decimal weight = weightProfile.GetWeight(reading.SourceId, definition.DefaultWeight);
            decimal effectiveWeight = weight * reading.Confidence.Value;
            decimal contribution = reading.Score * effectiveWeight;

            weightedSum += contribution;
            totalEffectiveWeight += effectiveWeight;

            contributions.Add(SignalContribution.IncludedContribution(reading.SourceId, reading.Score, reading.Confidence.Value, weight, contribution));
        }

        decimal value = totalEffectiveWeight == 0m ? 0m : weightedSum / totalEffectiveWeight;
        SignalDirection direction = value > neutralThreshold ? SignalDirection.Bullish
            : value < -neutralThreshold ? SignalDirection.Bearish
            : SignalDirection.Neutral;

        return new CompositeScore(value, direction, contributions);
    }
}
