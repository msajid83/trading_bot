namespace TradingBot.Domain.Risk;

/// <summary>
/// The complete result of one <see cref="PreTradeRiskEngine.Evaluate"/> call: the final
/// <see cref="RiskDecision"/> plus every individual <see cref="RiskCheckOutcome"/> that produced
/// it. All twelve checks always run — an approval is not merely "no reason found to reject", it
/// is "all twelve categories were positively confirmed" — so <see cref="Outcomes"/> lets an
/// operator see the full picture (including which checks passed) for any decision, not only
/// rejections.
/// </summary>
public sealed record PreTradeRiskEvaluation(RiskDecision Decision, IReadOnlyList<RiskCheckOutcome> Outcomes);
