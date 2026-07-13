using TradingBot.Domain.Account;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Configuration;

namespace TradingBot.Application.Dashboard;

/// <summary>
/// Everything <see cref="DashboardSnapshotService.GetSnapshotAsync"/> can honestly report right
/// now. Follows the same "an honest, minimal contract beats a wide one with unpopulated fields"
/// convention <c>Diagnostics.HeartbeatTracker</c>/health already established: overview, health,
/// and balances are genuinely live; the scanner/data-quality fields are real, on-demand candle
/// fetches. Exposure, P&amp;L, regime, signals, rejected opportunities, and circuit breakers are
/// each paired with an <c>*Available</c>/<c>*UnavailableReason</c> rather than a fabricated empty
/// value, because no live strategy/risk/execution orchestration loop or persisted trade/position
/// history exists in this codebase yet to produce them — see ADR 0032.
/// </summary>
public sealed record DashboardSnapshot(
    BotOperationalState BotState,
    OperatingMode OperatingMode,
    bool IsLive,
    bool IsReady,
    double UptimeSeconds,
    bool BalancesAvailable,
    string? BalancesUnavailableReason,
    IReadOnlyList<AccountBalance> Balances,
    bool ScannerAvailable,
    string? ScannerUnavailableReason,
    IReadOnlyList<ScannerSnapshotEntry> Scanner)
{
    /// <summary>Exposure, P&amp;L, regime, signals, rejected opportunities, and circuit breakers
    /// are always unavailable for the same reason — no live orchestration loop or persisted
    /// history exists yet — so the Service composes this one shared explanation rather than
    /// repeating it five times.</summary>
    public const string NoLiveOrchestrationReason =
        "No live strategy/risk/execution orchestration loop is running yet, so this data has nothing to report on.";
}
