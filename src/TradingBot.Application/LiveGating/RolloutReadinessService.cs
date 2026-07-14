using TradingBot.Domain.LiveGating;
using TradingBot.Domain.PaperTrading;
using TradingBot.Domain.Reporting;
using TradingBot.Domain.Validation;

namespace TradingBot.Application.LiveGating;

/// <summary>
/// Orchestrates the "readiness report" this stage's objective names: evaluates every mandated
/// rollout step against its own caller-supplied evidence and criteria, then combines the four
/// verdicts into one <see cref="RolloutReadinessReport"/>. Every actual evaluation still happens in
/// the pure Domain evaluators (<see cref="PromotionGate"/>, <see cref="SoakEvaluator"/> ×2,
/// <see cref="ShadowGateEvaluator"/>) — this class adds only the orchestration of calling all four,
/// never a second copy of any threshold-comparison logic.
/// </summary>
public static class RolloutReadinessService
{
    public static RolloutReadinessReport Evaluate(
        WalkForwardResult walkForwardResult, PromotionCriteria walkForwardCriteria,
        TimeSpan paperTradingElapsed, PerformanceReport paperTradingReport, SoakCriteria paperTradingCriteria,
        TimeSpan testnetSoakElapsed, PerformanceReport testnetSoakReport, SoakCriteria testnetSoakCriteria,
        IReadOnlyList<ShadowDecisionRecord> shadowDecisions, ShadowGateCriteria shadowCriteria)
    {
        PromotionGateResult walkForwardGate = PromotionGate.Evaluate(walkForwardResult, walkForwardCriteria);
        SoakResult paperTradingGate = SoakEvaluator.Evaluate(paperTradingElapsed, paperTradingReport, paperTradingCriteria);
        SoakResult testnetSoakGate = SoakEvaluator.Evaluate(testnetSoakElapsed, testnetSoakReport, testnetSoakCriteria);
        ShadowGateResult shadowGate = ShadowGateEvaluator.Evaluate(shadowDecisions, shadowCriteria);

        return new RolloutReadinessReport(walkForwardGate, paperTradingGate, testnetSoakGate, shadowGate);
    }
}
