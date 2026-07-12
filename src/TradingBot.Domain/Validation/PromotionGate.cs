using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Validation;

/// <summary>
/// The final synthesis step of the validation suite: decides whether a <see cref="WalkForwardResult"/>
/// clears a set of <see cref="PromotionCriteria"/> thresholds, gating a strategy's progression through
/// <c>Configuration.OperatingMode</c>'s mandated rollout sequence (Simulation → Backtest → WalkForward →
/// Paper → Testnet → LiveShadow → ...). This is advisory only: it produces a pass/fail verdict with
/// reasons for a caller to act on, and never itself flips a mode, mirroring every other pure Domain
/// engine in this codebase — actually changing `OperatingMode` remains a deliberate, human-gated
/// Application/Service-layer concern.
/// </summary>
public static class PromotionGate
{
    public static PromotionGateResult Evaluate(WalkForwardResult result, PromotionCriteria criteria)
    {
        Guard.AgainstNull(result, nameof(result));
        Guard.AgainstNull(criteria, nameof(criteria));

        var reasons = new List<string>();

        if (criteria.MinFolds is { } minFolds && result.TotalFolds < minFolds)
        {
            reasons.Add($"TotalFolds ({result.TotalFolds}) is below the required minimum ({minFolds}).");
        }

        if (criteria.MinStabilityScore is { } minStability && result.StabilityScore.Value < minStability.Value)
        {
            reasons.Add($"StabilityScore ({result.StabilityScore}) is below the required minimum ({minStability}).");
        }

        if (criteria.MinAggregateWinRate is { } minWinRate && result.AggregateWinRate.Value < minWinRate.Value)
        {
            reasons.Add($"AggregateWinRate ({result.AggregateWinRate}) is below the required minimum ({minWinRate}).");
        }

        if (criteria.MaxWorstDrawdown is { } maxDrawdown && result.WorstDrawdown.Value > maxDrawdown.Value)
        {
            reasons.Add($"WorstDrawdown ({result.WorstDrawdown}) exceeds the allowed maximum ({maxDrawdown}).");
        }

        return new PromotionGateResult(reasons.Count == 0, reasons);
    }
}
