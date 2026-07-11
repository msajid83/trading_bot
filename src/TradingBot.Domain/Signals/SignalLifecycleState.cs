namespace TradingBot.Domain.Signals;

/// <summary>
/// Lifecycle of a single <see cref="Signal"/> instance. A signal starts <see cref="Active"/>
/// and ends in exactly one terminal state: it either times out (<see cref="Expired"/>), is
/// overtaken by a newer reading before a strategy acts on it (<see cref="Superseded"/>), or is
/// consumed by a strategy to build a TradeIntent (<see cref="Consumed"/>).
/// </summary>
public enum SignalLifecycleState
{
    Active,
    Expired,
    Superseded,
    Consumed,
}
