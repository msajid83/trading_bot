namespace TradingBot.Domain.Safety;

/// <summary>
/// Enumerates the pause/halt triggers listed in docs_governance/09_Operational_Safety_Policy.md.
/// Kept as a closed set here (rather than a free-form string) so callers cannot invent new
/// halt reasons without a corresponding code review of this file.
/// </summary>
public enum SafetyTrigger
{
    StaleMarketData,
    ClockDrift,
    UncertainConnection,
    UnresolvedReconciliationMismatch,
    MissingProtectiveOrder,
    RepeatedOrderRejection,
    DatabaseFailure,
    DiskFailure,
    RiskEngineFailure,
    PermissionChange,
    SevereDrawdown,
    ManualEmergencyStop,
}
