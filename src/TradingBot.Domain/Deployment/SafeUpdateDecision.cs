namespace TradingBot.Domain.Deployment;

/// <summary><see cref="SafeUpdateEvaluator.Evaluate"/>'s verdict: whether it is safe to proceed
/// with applying an update, and every reason it is not, collected — the same "collect every
/// violation, not just the first" discipline this codebase's other gate evaluators
/// (<c>Futures.FuturesTradingGateEvaluator</c>, <c>LiveGating.RolloutReadinessReport</c>) already
/// established.</summary>
public sealed record SafeUpdateDecision(bool Proceed, IReadOnlyList<string> Reasons);
