namespace TradingBot.Domain.Futures;

/// <summary>The outcome of <see cref="FuturesTradingGateEvaluator.Evaluate"/>. <see cref="Reasons"/>
/// lists every failing condition, not just the first — the same "collect every violation" discipline
/// <c>Risk.PreTradeRiskEngine</c> and <c>Validation.PromotionGate</c> already established, so a
/// denied futures order path is fully explainable in one report.</summary>
public sealed record FuturesTradingGateResult(bool Allowed, IReadOnlyList<string> Reasons);
