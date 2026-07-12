using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Validation;

/// <summary>
/// Configurable thresholds a <see cref="WalkForwardResult"/> must clear before
/// <see cref="PromotionGate"/> will pass a strategy toward the next stage of
/// <c>Configuration.OperatingMode</c>'s mandated rollout progression. Every criterion is optional
/// and defaults to unset — matching the "permissive unless explicitly configured" convention used
/// by every parameters type since stage 22, since the governing policy for what "good enough"
/// means belongs to the caller (a promotion decision), not a hard-coded default here.
/// </summary>
public sealed record PromotionCriteria
{
    private PromotionCriteria(
        int? minFolds, Percentage? minStabilityScore, Percentage? minAggregateWinRate, Percentage? maxWorstDrawdown)
    {
        MinFolds = minFolds;
        MinStabilityScore = minStabilityScore;
        MinAggregateWinRate = minAggregateWinRate;
        MaxWorstDrawdown = maxWorstDrawdown;
    }

    public int? MinFolds { get; }

    public Percentage? MinStabilityScore { get; }

    public Percentage? MinAggregateWinRate { get; }

    public Percentage? MaxWorstDrawdown { get; }

    public static PromotionCriteria Create(
        int? minFolds = null, Percentage? minStabilityScore = null, Percentage? minAggregateWinRate = null,
        Percentage? maxWorstDrawdown = null)
    {
        if (minFolds is { } folds)
        {
            Guard.AgainstNegativeOrZero(folds, nameof(minFolds));
        }

        return new PromotionCriteria(minFolds, minStabilityScore, minAggregateWinRate, maxWorstDrawdown);
    }
}
