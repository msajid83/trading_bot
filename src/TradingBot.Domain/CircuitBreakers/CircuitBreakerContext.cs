using TradingBot.Domain.Configuration;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;

namespace TradingBot.Domain.CircuitBreakers;

/// <summary>
/// Everything <see cref="CircuitBreakerEngine"/> needs to evaluate one point in time — the
/// circuit-breaker analogue of <c>Risk.PreTradeRiskContext</c>/<c>Sizing.PositionSizingContext</c>.
/// <see cref="PeakEquity"/> is the caller's own running high-water mark, not derived here — this
/// stage performs no equity-curve bookkeeping of its own, matching every prior Domain-layer
/// stage's boundary between "compute over supplied data" and "track that data over time".
/// <see cref="SafetyMachine"/> is optional: when supplied, a fired system-scoped breaker drives it
/// (guarded by its own <c>CanTransitionTo</c> so an already-Halted/EmergencyStopped machine is
/// never re-triggered); when omitted, the engine is a pure advisory computation.
/// </summary>
public sealed record CircuitBreakerContext(
    IReadOnlyList<ClosedTradeOutcome> ClosedTrades,
    decimal CurrentEquity,
    decimal PeakEquity,
    Instant EvaluatedAtUtc,
    TradingPolicy Policy,
    CircuitBreakerParameters Parameters,
    IReadOnlyList<ActiveCooldown>? ActiveCooldowns = null,
    SafetyStateMachine? SafetyMachine = null);
