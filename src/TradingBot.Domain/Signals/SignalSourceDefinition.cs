using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Signals;

/// <summary>Static metadata for one registered signal source: what category it belongs to and how
/// much weight it carries in a composite score by default, before any per-source override from a
/// <see cref="SignalWeightProfile"/>.</summary>
public sealed record SignalSourceDefinition
{
    private SignalSourceDefinition(SignalSourceId id, string displayName, SignalCategory category, decimal defaultWeight)
    {
        Id = id;
        DisplayName = displayName;
        Category = category;
        DefaultWeight = defaultWeight;
    }

    public SignalSourceId Id { get; }

    public string DisplayName { get; }

    public SignalCategory Category { get; }

    public decimal DefaultWeight { get; }

    public static SignalSourceDefinition Create(SignalSourceId id, string displayName, SignalCategory category, decimal defaultWeight = 1m)
    {
        Guard.AgainstNullOrWhiteSpace(displayName, nameof(displayName));
        Guard.AgainstNegative(defaultWeight, nameof(defaultWeight));

        return new SignalSourceDefinition(id, displayName, category, defaultWeight);
    }
}
