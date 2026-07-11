namespace TradingBot.Domain.Configuration;

/// <summary>
/// The mandatory rollout progression from docs_governance/09_Operational_Safety_Policy.md:
/// Simulation → Backtest → Walk-forward → Paper → Testnet → Live shadow → Manual micro-size
/// live → Capped autonomous live. Enum order matches that progression so callers can compare
/// modes ordinally (e.g. "is this mode at or beyond Testnet") without a separate lookup table.
/// Live trading (<see cref="TradingPolicy.LiveTradingEnabled"/>) may only be true when the mode
/// is <see cref="LiveShadow"/>, <see cref="LiveManual"/>, or <see cref="LiveAutonomous"/>.
/// </summary>
public enum OperatingMode
{
    Simulation,
    Backtest,
    WalkForward,
    Paper,
    Testnet,
    LiveShadow,
    LiveManual,
    LiveAutonomous,
}
