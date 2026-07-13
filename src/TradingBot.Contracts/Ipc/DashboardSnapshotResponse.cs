namespace TradingBot.Contracts.Ipc;

/// <summary>
/// The Windows Service's self-reported dashboard state, answered over the IPC channel. Follows
/// <see cref="HealthStatusResponse"/>'s own established convention: every field reflects
/// something the Service genuinely tracks right now, never a placeholder for state a future
/// stage will wire up. No live strategy/risk/execution orchestration loop exists in the Service
/// yet (see <c>Worker</c>'s own doc comment — its heartbeat is "scaffolding for later stages'
/// real orchestration"), and no position/trade/rejected-intent history is persisted yet — so
/// exposure, P&amp;L, regime, signals, rejected opportunities, and circuit breakers are each
/// reported through an explicit <c>*Available</c>/<c>*UnavailableReason</c> pair rather than a
/// fabricated zero or empty list standing in for "not tracked." Overview/health and balances are
/// genuinely live (bot state machine, heartbeat, readiness checks, a real signed account query);
/// the scanner/data-quality fields are computed on demand from real historical candles fetched
/// for <c>Configuration.TradingPolicy.AllowedSymbols</c>.
/// </summary>
public sealed record DashboardSnapshotResponse
{
    // ---- Overview / health ----

    public required string BotState { get; init; }

    public required string OperatingMode { get; init; }

    public required double UptimeSeconds { get; init; }

    public required bool IsLive { get; init; }

    public required bool IsReady { get; init; }

    public required DateTimeOffset TimestampUtc { get; init; }

    /// <summary>Echoes <see cref="DashboardSnapshotRequest.CorrelationId"/> back, same reason as <see cref="HealthStatusResponse.CorrelationId"/>.</summary>
    public required Guid CorrelationId { get; init; }

    // ---- Balances ----

    public required bool BalancesAvailable { get; init; }

    public string? BalancesUnavailableReason { get; init; }

    public required IReadOnlyList<BalanceDto> Balances { get; init; }

    // ---- Exposure (open positions) — no persisted position store exists yet ----

    public required bool ExposureAvailable { get; init; }

    public string? ExposureUnavailableReason { get; init; }

    // ---- P&L — no persisted trade history exists yet ----

    public required bool PnlAvailable { get; init; }

    public string? PnlUnavailableReason { get; init; }

    // ---- Scanner / data quality (shared source: real, on-demand candle fetch) ----

    public required bool ScannerAvailable { get; init; }

    public string? ScannerUnavailableReason { get; init; }

    public required IReadOnlyList<ScannerEntryDto> Scanner { get; init; }

    public required bool DataQualityAvailable { get; init; }

    public string? DataQualityUnavailableReason { get; init; }

    // ---- Regime — needs an indicator-evidence pipeline not yet wired into the Service ----

    public required bool RegimeAvailable { get; init; }

    public string? RegimeUnavailableReason { get; init; }

    // ---- Signals — same reason as regime ----

    public required bool SignalsAvailable { get; init; }

    public string? SignalsUnavailableReason { get; init; }

    // ---- Rejected opportunities — no live loop is proposing/rejecting trades yet ----

    public required bool RejectedOpportunitiesAvailable { get; init; }

    public string? RejectedOpportunitiesUnavailableReason { get; init; }

    // ---- Circuit breakers — no live loop is tracking closed-trade outcomes yet ----

    public required bool BreakersAvailable { get; init; }

    public string? BreakersUnavailableReason { get; init; }
}
