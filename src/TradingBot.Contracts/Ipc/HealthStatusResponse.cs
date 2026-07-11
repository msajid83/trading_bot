namespace TradingBot.Contracts.Ipc;

/// <summary>
/// The Windows Service's self-reported health, as answered over the IPC channel. Fields are
/// deliberately limited to what the Service actually tracks as of this stage (process
/// lifecycle, uptime, startup recovery) rather than including placeholder fields for state
/// (safety posture, operating mode) that later stages will wire up — an honest, minimal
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
}
