namespace TradingBot.Domain.Safety;

/// <summary>
/// System-wide trading safety posture, mirroring docs_governance/09_Operational_Safety_Policy.md.
/// <see cref="Normal"/> is the only state in which new trades may be initiated;
/// <see cref="Degraded"/> is an early-warning state (e.g. a data feed is late but not yet
/// stale); <see cref="Halted"/> stops new trading while existing exposure is managed;
/// <see cref="EmergencyStopped"/> is the hardest stop and can be reached directly from any
/// other state.
/// </summary>
public enum SafetyState
{
    Normal,
    Degraded,
    Halted,
    Recovering,
    EmergencyStopped,
}
