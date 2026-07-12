using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Signals;

/// <summary>
/// Per-source weight overrides for composite scoring — the "configurable weights" this stage's
/// objective calls for. A source not present in the profile falls back to its registered
/// <see cref="SignalSourceDefinition.DefaultWeight"/>. A weight of zero is a valid override,
/// effectively disabling a source's contribution without removing its registration.
/// </summary>
public sealed class SignalWeightProfile
{
    private readonly IReadOnlyDictionary<SignalSourceId, decimal> _overrides;

    private SignalWeightProfile(IReadOnlyDictionary<SignalSourceId, decimal> overrides)
    {
        _overrides = overrides;
    }

    public static SignalWeightProfile Empty { get; } = new(new Dictionary<SignalSourceId, decimal>());

    public static SignalWeightProfile Create(IReadOnlyDictionary<SignalSourceId, decimal> overrides)
    {
        Guard.AgainstNull(overrides, nameof(overrides));

        foreach (KeyValuePair<SignalSourceId, decimal> entry in overrides)
        {
            Guard.AgainstNegative(entry.Value, nameof(overrides));
        }

        return new SignalWeightProfile(new Dictionary<SignalSourceId, decimal>(overrides));
    }

    public decimal GetWeight(SignalSourceId sourceId, decimal defaultWeight) =>
        _overrides.TryGetValue(sourceId, out decimal weight) ? weight : defaultWeight;
}
