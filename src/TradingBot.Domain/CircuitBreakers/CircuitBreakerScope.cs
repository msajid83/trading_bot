namespace TradingBot.Domain.CircuitBreakers;

/// <summary>
/// Whether a fired breaker affects the whole system or only one strategy/symbol.
/// <see cref="CircuitBreakerKind.StrategyLoss"/> and <see cref="CircuitBreakerKind.SymbolLoss"/>
/// are the only kinds that ever produce a non-<see cref="System"/> scope; every other kind is
/// inherently system-wide.
/// </summary>
public enum CircuitBreakerScope
{
    System,
    Strategy,
    Symbol,
}
