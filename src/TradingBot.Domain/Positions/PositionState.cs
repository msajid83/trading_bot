namespace TradingBot.Domain.Positions;

/// <summary>
/// Lifecycle of a <see cref="Position"/>. <see cref="Liquidated"/> is reachable from any
/// non-terminal state because a forced liquidation (margin call, safety circuit breaker) can
/// happen at any point in a position's life, not just while it is being deliberately closed.
/// </summary>
public enum PositionState
{
    Opening,
    Open,
    Reducing,
    Closing,
    Closed,
    Liquidated,
}
