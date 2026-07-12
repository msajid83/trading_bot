namespace TradingBot.Domain.Validation;

/// <summary>The outcome of <see cref="PromotionGate.Evaluate"/>. <see cref="Reasons"/> lists every
/// failing criterion, not just the first — mirroring <c>Risk.PreTradeRiskEngine</c> and
/// <c>Configuration.TradingPolicy.Validate</c>'s established "collect every violation" convention,
/// so a rejected promotion is fully explainable in one report rather than one failure at a time.</summary>
public sealed record PromotionGateResult(bool Passed, IReadOnlyList<string> Reasons);
