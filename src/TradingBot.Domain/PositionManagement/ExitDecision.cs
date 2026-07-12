using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.PositionManagement;

/// <summary>The outcome of one <see cref="ProtectiveExitTracker.Evaluate"/> call.</summary>
public sealed record ExitDecision
{
    private ExitDecision(ExitActionKind action, Percentage exitFraction, Price? triggerPrice, bool dustAdjusted, string explanation)
    {
        Action = action;
        ExitFraction = exitFraction;
        TriggerPrice = triggerPrice;
        DustAdjusted = dustAdjusted;
        Explanation = explanation;
    }

    public ExitActionKind Action { get; }

    /// <summary>Zero when <see cref="Action"/> is <see cref="ExitActionKind.None"/>; otherwise the
    /// fraction of the position's current remaining quantity to exit (1.0 for a full exit).</summary>
    public Percentage ExitFraction { get; }

    /// <summary><see langword="null"/> when <see cref="Action"/> is <see cref="ExitActionKind.None"/>.</summary>
    public Price? TriggerPrice { get; }

    /// <summary><see langword="true"/> when a partial take-profit's fraction was bumped up to a
    /// full exit because the remaining dust would have fallen below the exchange's minimum
    /// tradable quantity — see <c>Exchange.LotSizeFilter.MinQty</c>.</summary>
    public bool DustAdjusted { get; }

    public string Explanation { get; }

    public static ExitDecision NoAction(string explanation)
    {
        Guard.AgainstNullOrWhiteSpace(explanation, nameof(explanation));
        return new ExitDecision(ExitActionKind.None, Percentage.Create(0m), null, false, explanation);
    }

    public static ExitDecision Exit(ExitActionKind action, Percentage exitFraction, Price triggerPrice, bool dustAdjusted, string explanation)
    {
        Guard.AgainstNullOrWhiteSpace(explanation, nameof(explanation));

        if (action == ExitActionKind.None)
        {
            throw new ArgumentException("An exit decision must carry a specific action, not None.", nameof(action));
        }

        if (exitFraction.Value <= 0m)
        {
            throw new ArgumentException("exitFraction must be strictly positive for an exit decision.", nameof(exitFraction));
        }

        return new ExitDecision(action, exitFraction, triggerPrice, dustAdjusted, explanation);
    }
}
