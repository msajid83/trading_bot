using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.CircuitBreakers;

/// <summary>
/// A previously-fired <see cref="CircuitBreakerAction.Cooldown"/> breaker still (or possibly no
/// longer) in effect. The caller is responsible for persisting these between evaluations and
/// passing the still-relevant ones back in via <see cref="CircuitBreakerContext.ActiveCooldowns"/>
/// — <see cref="CircuitBreakerEngine"/> itself holds no state between calls, matching every other
/// engine in this codebase. <see cref="IsActive"/> is the only recovery mechanism a cooldown has:
/// simply reaching <see cref="ExpiresAtUtc"/>, with no operator action required.
/// </summary>
public sealed record ActiveCooldown(
    CircuitBreakerKind Kind, CircuitBreakerScope Scope, string? ScopeKey, Instant TriggeredAtUtc, Instant ExpiresAtUtc, string Reason)
{
    public bool IsActive(Instant nowUtc) => nowUtc.Value < ExpiresAtUtc.Value;
}
