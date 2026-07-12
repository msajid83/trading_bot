namespace TradingBot.Domain.Strategies;

/// <summary>
/// A strategy plugin instance's lifecycle: registered with its manifest and requested parameter
/// values, then either validated (signature verified, compatible, parameters valid) or rejected
/// outright. Only a validated instance can ever become active; from there it can be paused and
/// resumed, or stopped from either active or paused.
/// </summary>
public enum StrategyLifecycleState
{
    Registered,
    Validated,
    Rejected,
    Active,
    Paused,
    Stopped,
}
