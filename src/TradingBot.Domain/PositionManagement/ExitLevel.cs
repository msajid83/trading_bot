using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.PositionManagement;

/// <summary>
/// One partial take-profit rung: exit <see cref="ExitFraction"/> of the position's *remaining*
/// quantity once price reaches <see cref="TriggerPrice"/>. A plan with several of these is how
/// scaling out of a position in stages is expressed — see
/// <see cref="ProtectiveExitPlan.TakeProfitLevels"/>.
/// </summary>
public sealed record ExitLevel
{
    private ExitLevel(Price triggerPrice, Percentage exitFraction, string label)
    {
        TriggerPrice = triggerPrice;
        ExitFraction = exitFraction;
        Label = label;
    }

    public Price TriggerPrice { get; }

    /// <summary>Fraction of the position's quantity *at the time this level fires* to exit —
    /// not a fraction of the original opening size.</summary>
    public Percentage ExitFraction { get; }

    /// <summary>Human-readable identifier (e.g. "TP1") surfaced in <see cref="ExitDecision.Explanation"/>.</summary>
    public string Label { get; }

    public static ExitLevel Create(Price triggerPrice, Percentage exitFraction, string label)
    {
        Guard.AgainstNullOrWhiteSpace(label, nameof(label));

        if (exitFraction.Value <= 0m)
        {
            throw new ArgumentException("exitFraction must be strictly positive.", nameof(exitFraction));
        }

        return new ExitLevel(triggerPrice, exitFraction, label);
    }
}
