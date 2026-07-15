namespace TradingBot.Domain.Futures;

/// <summary>The full result of <see cref="FuturesCircuitBreakerEngine.Evaluate"/>.</summary>
public sealed record FuturesCircuitBreakerEvaluation(IReadOnlyList<FuturesCircuitBreakerOutcome> Outcomes, bool SystemHaltRequired);
