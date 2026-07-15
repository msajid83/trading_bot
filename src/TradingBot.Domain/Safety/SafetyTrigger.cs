namespace TradingBot.Domain.Safety;

/// <summary>
/// Enumerates the pause/halt triggers listed in docs_governance/09_Operational_Safety_Policy.md.
/// Kept as a closed set here (rather than a free-form string) so callers cannot invent new
/// halt reasons without a corresponding code review of this file. <see cref="DailyLossLimitExceeded"/>
/// through <see cref="ConsecutiveLossLimitExceeded"/> were added in stage 24
/// (<c>CircuitBreakers.CircuitBreakerEngine</c>) for the system-wide loss/drawdown circuit
/// breakers that stage's own objective names; <see cref="SevereDrawdown"/> (already present since
/// stage 2) is reused directly for the drawdown breaker rather than duplicated.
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

    /// <summary>Cumulative realized loss for the current UTC calendar day breached
    /// <c>Configuration.TradingPolicy.MaxDailyLossPercent</c>.</summary>
    DailyLossLimitExceeded,

    /// <summary>Cumulative realized loss over the trailing 7 days breached the configured weekly
    /// loss limit.</summary>
    WeeklyLossLimitExceeded,

    /// <summary>Cumulative realized loss over the configured rolling window breached the
    /// configured rolling loss limit.</summary>
    RollingLossLimitExceeded,

    /// <summary>A single trade's realized loss, as a fraction of equity, breached the configured
    /// per-trade loss limit.</summary>
    PerTradeLossLimitExceeded,

    /// <summary>The number of consecutive losing trades breached the configured maximum.</summary>
    ConsecutiveLossLimitExceeded,

    /// <summary>USDS-M futures account maintenance margin ratio (<c>TotalMaintMargin /
    /// TotalMarginBalance</c>) breached the configured maximum — added in stage 39
    /// (<c>Futures.FuturesCircuitBreakerEngine</c>) for the futures-specific circuit breakers
    /// that stage's objective names.</summary>
    FuturesMaintenanceMarginBreach,

    /// <summary>USDS-M futures account unrealized loss, as a fraction of total margin balance,
    /// breached the configured maximum.</summary>
    FuturesUnrealizedLossLimitExceeded,
}
