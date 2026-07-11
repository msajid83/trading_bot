using TradingBot.Domain.Bot;
using TradingBot.Domain.Primitives;
using TradingBot.Infrastructure.Diagnostics;

namespace TradingBot.Service;

/// <summary>
/// Drives the <see cref="BotStateMachine"/> through its process lifecycle
/// (Initializing → Running → ShuttingDown → Stopped) and, on a graceful stop, updates the
/// startup marker to record a clean shutdown. The heartbeat loop itself is scaffolding for
/// later stages' real orchestration (market data ingestion, strategy evaluation, risk engine,
/// execution).
/// </summary>
public sealed partial class Worker(
    ILogger<Worker> logger,
    TimeProvider timeProvider,
    BotStateMachine botStateMachine,
    StartupMarker startupMarker,
    StartupMarkerStore markerStore) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        botStateMachine.MarkRunning(Instant.FromUtc(timeProvider.GetUtcNow()));
        LogRunning(logger);

        while (!stoppingToken.IsCancellationRequested)
        {
            // TimeProvider.GetUtcNow() is a cheap struct read; the generated LogHeartbeat method
            // already no-ops internally when Information logging is disabled.
#pragma warning disable CA1873
            LogHeartbeat(logger, timeProvider.GetUtcNow(), botStateMachine.State);
#pragma warning restore CA1873

            await Task.Delay(TimeSpan.FromSeconds(1), timeProvider, stoppingToken);
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        Instant now = Instant.FromUtc(timeProvider.GetUtcNow());

        if (botStateMachine.CanTransitionTo(BotOperationalState.ShuttingDown))
        {
            botStateMachine.BeginShutdown(now, "Host shutdown requested.");
        }

        await base.StopAsync(cancellationToken).ConfigureAwait(false);

        if (botStateMachine.CanTransitionTo(BotOperationalState.Stopped))
        {
            botStateMachine.MarkStopped(now);
        }

        // Best-effort: a clean-shutdown marker write racing the process actually exiting is an
        // inherent limitation of any crash-detection scheme, not something to retry indefinitely
        // during shutdown.
        await markerStore.SaveAsync(startupMarker.WithCleanShutdown(now), CancellationToken.None).ConfigureAwait(false);
        LogCleanShutdown(logger);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Worker running; bot state machine transitioned to Running.")]
    private static partial void LogRunning(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Worker heartbeat at {UtcNow:O}; bot state {BotState}.")]
    private static partial void LogHeartbeat(ILogger logger, DateTimeOffset utcNow, BotOperationalState botState);

    [LoggerMessage(Level = LogLevel.Information, Message = "Clean shutdown marker recorded.")]
    private static partial void LogCleanShutdown(ILogger logger);
}
