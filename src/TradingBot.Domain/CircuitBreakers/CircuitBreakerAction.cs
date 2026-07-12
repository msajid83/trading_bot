namespace TradingBot.Domain.CircuitBreakers;

/// <summary>
/// The severity of a fired breaker. <see cref="Cooldown"/> is a fixed, automatically-expiring
/// pause — the affected scope resumes on its own once <see cref="ActiveCooldown.ExpiresAtUtc"/>
/// passes, no matter what the underlying numbers do in the meantime. <see cref="Lockout"/> has no
/// expiry the engine itself will honor; per <c>Safety.SafetyStateMachine</c>'s own design
/// ("the domain layer has no notion of automatic recovery"), resuming from a lockout requires an
/// explicit operator action, never a timer.
/// </summary>
public enum CircuitBreakerAction
{
    Cooldown,
    Lockout,
}
