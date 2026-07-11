namespace TradingBot.Domain.Bot;

/// <summary>Lifecycle of the trading service process itself, distinct from
/// <see cref="Safety.SafetyState"/> (which tracks trading safety posture while the process is
/// running).</summary>
public enum BotOperationalState
{
    Initializing,
    Running,
    Paused,
    Halted,
    EmergencyStopped,
    ShuttingDown,
    Stopped,
}
