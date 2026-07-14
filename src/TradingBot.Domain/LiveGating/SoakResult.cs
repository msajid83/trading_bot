namespace TradingBot.Domain.LiveGating;

/// <summary>Result of one <see cref="SoakEvaluator.Evaluate"/> call — every failing threshold
/// collected, mirroring <c>Validation.PromotionGateResult</c>'s shape.</summary>
public sealed record SoakResult(bool Passed, IReadOnlyList<string> Reasons);
