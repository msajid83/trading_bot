namespace TradingBot.Contracts.Ipc;

/// <summary>
/// The Windows Service's self-reported health, as answered over the IPC channel. Fields are
/// deliberately limited to what the Service actually tracks (process lifecycle, uptime, startup
/// recovery, readiness/liveness, resource usage) rather than including placeholder fields for
/// state (safety posture, operating mode) that later stages will wire up — an honest, minimal
/// contract beats a wide one with unpopulated fields.
/// </summary>
public sealed record HealthStatusResponse
{
    public required string BotState { get; init; }

    public required bool IsHealthy { get; init; }

    public required double UptimeSeconds { get; init; }

    public required int ProcessId { get; init; }

    /// <summary>Whether the Service detected, at this run's startup, that the previous run did
    /// not reach a clean shutdown (crash, kill, power loss). See
    /// <c>TradingBot.Domain.Bot.StartupMarker</c>.</summary>
    public required bool RecoveredFromUncleanShutdown { get; init; }

    public required string ServiceVersion { get; init; }

    public required DateTimeOffset TimestampUtc { get; init; }

    /// <summary>Echoes <see cref="HealthStatusRequest.CorrelationId"/> back so the caller can tie
    /// its own logs to the Service's log lines for this exact request.</summary>
    public required Guid CorrelationId { get; init; }

    /// <summary>Whether the Worker's heartbeat loop is still ticking (see
    /// <c>TradingBot.Application.Diagnostics.HeartbeatTracker</c>) — narrower than
    /// <see cref="IsHealthy"/>, which reflects the bot state machine, not the heartbeat.</summary>
    public required bool IsLive { get; init; }

    /// <summary>Whether every registered readiness check (database connectivity, disk space, ...)
    /// currently passes.</summary>
    public required bool IsReady { get; init; }

    public required IReadOnlyList<ReadinessCheckDto> ReadinessChecks { get; init; }

    public required double CpuUsagePercent { get; init; }

    public required long WorkingSetBytes { get; init; }

    public required long DiskFreeBytes { get; init; }

    public required long DiskTotalBytes { get; init; }
}
