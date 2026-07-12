using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.CircuitBreakers;

/// <summary>One <see cref="CircuitBreakerKind"/>'s verdict for one scope key (a strategy name, a
/// symbol, or <see langword="null"/> for system-scoped kinds).</summary>
public sealed record CircuitBreakerOutcome
{
    private CircuitBreakerOutcome(
        CircuitBreakerKind kind,
        CircuitBreakerScope scope,
        string? scopeKey,
        bool triggered,
        CircuitBreakerAction? action,
        string explanation)
    {
        Kind = kind;
        Scope = scope;
        ScopeKey = scopeKey;
        Triggered = triggered;
        Action = action;
        Explanation = explanation;
    }

    public CircuitBreakerKind Kind { get; }

    public CircuitBreakerScope Scope { get; }

    /// <summary>The strategy name or symbol this outcome concerns; <see langword="null"/> for
    /// <see cref="CircuitBreakerScope.System"/>.</summary>
    public string? ScopeKey { get; }

    public bool Triggered { get; }

    /// <summary><see langword="null"/> when <see cref="Triggered"/> is <see langword="false"/>.</summary>
    public CircuitBreakerAction? Action { get; }

    public string Explanation { get; }

    public static CircuitBreakerOutcome NotTriggered(CircuitBreakerKind kind, CircuitBreakerScope scope, string? scopeKey, string explanation)
    {
        Guard.AgainstNullOrWhiteSpace(explanation, nameof(explanation));
        return new CircuitBreakerOutcome(kind, scope, scopeKey, triggered: false, action: null, explanation);
    }

    public static CircuitBreakerOutcome Fired(
        CircuitBreakerKind kind, CircuitBreakerScope scope, string? scopeKey, CircuitBreakerAction action, string explanation)
    {
        Guard.AgainstNullOrWhiteSpace(explanation, nameof(explanation));
        return new CircuitBreakerOutcome(kind, scope, scopeKey, triggered: true, action, explanation);
    }
}
