namespace TradingBot.Domain.Futures;

/// <summary>The verdict of exactly one <see cref="FuturesCircuitBreakerKind"/> check.</summary>
public sealed record FuturesCircuitBreakerOutcome(FuturesCircuitBreakerKind Kind, bool Triggered, string Explanation)
{
    public static FuturesCircuitBreakerOutcome NotTriggered(FuturesCircuitBreakerKind kind, string explanation) =>
        new(kind, Triggered: false, explanation);

    public static FuturesCircuitBreakerOutcome Fired(FuturesCircuitBreakerKind kind, string explanation) =>
        new(kind, Triggered: true, explanation);
}
