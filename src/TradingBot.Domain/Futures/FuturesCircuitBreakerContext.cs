using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;

namespace TradingBot.Domain.Futures;

/// <summary>Everything <see cref="FuturesCircuitBreakerEngine"/> needs. <see cref="SafetyMachine"/>
/// is optional — supplying it lets the engine drive it directly, mirroring
/// <c>CircuitBreakers.CircuitBreakerContext</c>'s own optional wiring.</summary>
public sealed record FuturesCircuitBreakerContext(
    FuturesAccountSnapshot Account,
    Instant EvaluatedAtUtc,
    FuturesCircuitBreakerParameters Parameters,
    SafetyStateMachine? SafetyMachine = null);
