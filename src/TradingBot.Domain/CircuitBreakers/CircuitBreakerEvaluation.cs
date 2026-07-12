namespace TradingBot.Domain.CircuitBreakers;

/// <summary>
/// The complete result of one <see cref="CircuitBreakerEngine.Evaluate"/> call: every
/// <see cref="CircuitBreakerOutcome"/> (fired or not — the explainability precedent
/// <c>Risk.PreTradeRiskEvaluation</c> already established), the newly-fired
/// <see cref="ActiveCooldown"/>s the caller must persist and pass back into the next evaluation's
/// <c>CircuitBreakerContext.ActiveCooldowns</c>, and the resolved verdict: whether the system as a
/// whole must halt, and which individual strategies/symbols must be paused.
/// </summary>
public sealed record CircuitBreakerEvaluation(
    IReadOnlyList<CircuitBreakerOutcome> Outcomes,
    IReadOnlyList<ActiveCooldown> NewCooldowns,
    bool SystemHaltRequired,
    IReadOnlyList<string> HaltedStrategies,
    IReadOnlyList<string> HaltedSymbols);
