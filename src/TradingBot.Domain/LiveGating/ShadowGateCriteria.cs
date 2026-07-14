using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.LiveGating;

/// <summary>Configurable thresholds a collection of <c>PaperTrading.ShadowDecisionRecord</c>s must
/// clear before <see cref="ShadowGateEvaluator"/> will pass shadow mode — the same
/// optional-threshold convention as <see cref="SoakCriteria"/> and
/// <c>Validation.PromotionCriteria</c>.</summary>
public sealed record ShadowGateCriteria
{
    private ShadowGateCriteria(int? minDecisionCount, Percentage? maxRejectionRate)
    {
        MinDecisionCount = minDecisionCount;
        MaxRejectionRate = maxRejectionRate;
    }

    public int? MinDecisionCount { get; }

    /// <summary>The fraction of evaluated intents the real risk pipeline rejected. A high rejection
    /// rate in shadow mode usually means the strategy's own signal quality is the problem, not the
    /// risk engine — but the gate leaves that judgment call to whoever configures this threshold.</summary>
    public Percentage? MaxRejectionRate { get; }

    public static ShadowGateCriteria Create(int? minDecisionCount = null, Percentage? maxRejectionRate = null)
    {
        if (minDecisionCount is { } count)
        {
            Guard.AgainstNegativeOrZero(count, nameof(minDecisionCount));
        }

        return new ShadowGateCriteria(minDecisionCount, maxRejectionRate);
    }
}
