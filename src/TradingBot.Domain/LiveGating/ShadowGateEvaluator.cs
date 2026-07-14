using TradingBot.Domain.PaperTrading;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Risk;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.LiveGating;

/// <summary>Decides whether an accumulated history of <see cref="ShadowDecisionRecord"/>s clears
/// <see cref="ShadowGateCriteria"/>'s thresholds — the "shadow gate" step of the mandated rollout
/// progression, evaluated over every decision <c>ShadowDecisionEngine.Evaluate</c> has recorded so
/// far rather than any single one.</summary>
public static class ShadowGateEvaluator
{
    public static ShadowGateResult Evaluate(IReadOnlyList<ShadowDecisionRecord> records, ShadowGateCriteria criteria)
    {
        Guard.AgainstNull(records, nameof(records));
        Guard.AgainstNull(criteria, nameof(criteria));

        var reasons = new List<string>();

        if (criteria.MinDecisionCount is { } minCount && records.Count < minCount)
        {
            reasons.Add($"Decision count ({records.Count}) is below the required minimum ({minCount}).");
        }

        if (criteria.MaxRejectionRate is { } maxRejectionRate)
        {
            int rejectedCount = records.Count(r => r.RiskEvaluation.Decision.Outcome == RiskDecisionOutcome.Rejected);
            Percentage actualRejectionRate = records.Count == 0
                ? Percentage.Create(0m)
                : Percentage.Create((decimal)rejectedCount / records.Count);

            if (actualRejectionRate.Value > maxRejectionRate.Value)
            {
                reasons.Add($"Rejection rate ({actualRejectionRate}) exceeds the allowed maximum ({maxRejectionRate}).");
            }
        }

        return new ShadowGateResult(reasons.Count == 0, reasons);
    }
}
