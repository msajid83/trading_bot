using System.Text.Json;
using TradingBot.Application.Diagnostics;
using TradingBot.Application.Persistence;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Service;

/// <summary>
/// Drives the <see cref="BotStateMachine"/> through its process lifecycle
/// (Initializing → Running → ShuttingDown → Stopped), records every transition in the durable,
/// tamper-evident audit log, and, on a graceful stop, updates the startup marker to record a
/// clean shutdown. Also records each heartbeat tick with <see cref="HeartbeatTracker"/> (feeding
/// liveness probes) and periodically samples resource usage. The heartbeat loop itself is
/// scaffolding for later stages' real orchestration (market data ingestion, strategy evaluation,
/// risk engine, execution).
/// </summary>
public sealed partial class Worker(
    ILogger<Worker> logger,
    TimeProvider timeProvider,
    BotStateMachine botStateMachine,
    StartupMarker startupMarker,
    IStartupMarkerRepository startupMarkerRepository,
    IAuditLogRepository auditLogRepository,
    ICorrelationIdAccessor correlationIdAccessor,
    HeartbeatTracker heartbeatTracker,
    IResourceMonitor resourceMonitor,
    ResourceSnapshotTracker resourceSnapshotTracker) : BackgroundService
{
    // A resource sample roughly every 30 seconds is frequent enough to catch a slow leak or
    // fast disk fill without turning every heartbeat tick into an OS-level sampling call.
    private const int ResourceSampleEveryNthTick = 30;
    private int _tickCount;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Instant startingAt = Instant.FromUtc(timeProvider.GetUtcNow());
        await TransitionAsync(startingAt, () => botStateMachine.MarkRunning(startingAt), stoppingToken).ConfigureAwait(false);
        LogRunning(logger);

        while (!stoppingToken.IsCancellationRequested)
        {
            Instant tickAt = Instant.FromUtc(timeProvider.GetUtcNow());
            heartbeatTracker.RecordHeartbeat(tickAt);

            // TimeProvider.GetUtcNow() is a cheap struct read; the generated LogHeartbeat method
            // already no-ops internally when Information logging is disabled.
#pragma warning disable CA1873
            LogHeartbeat(logger, timeProvider.GetUtcNow(), botStateMachine.State);
#pragma warning restore CA1873

            if (++_tickCount % ResourceSampleEveryNthTick == 0)
            {
                await SampleResourcesAsync(tickAt, stoppingToken).ConfigureAwait(false);
            }

            await Task.Delay(TimeSpan.FromSeconds(1), timeProvider, stoppingToken);
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        Instant now = Instant.FromUtc(timeProvider.GetUtcNow());

        if (botStateMachine.CanTransitionTo(BotOperationalState.ShuttingDown))
        {
            await TransitionAsync(
                now, () => botStateMachine.BeginShutdown(now, "Host shutdown requested."), CancellationToken.None)
                .ConfigureAwait(false);
        }

        await base.StopAsync(cancellationToken).ConfigureAwait(false);

        if (botStateMachine.CanTransitionTo(BotOperationalState.Stopped))
        {
            await TransitionAsync(now, () => botStateMachine.MarkStopped(now), CancellationToken.None).ConfigureAwait(false);
        }

        // Best-effort: a clean-shutdown marker write racing the process actually exiting is an
        // inherent limitation of any crash-detection scheme, not something to retry indefinitely
        // during shutdown.
        await startupMarkerRepository.UpdateAsync(startupMarker.WithCleanShutdown(now), CancellationToken.None).ConfigureAwait(false);
        LogCleanShutdown(logger);
    }

    /// <summary>Runs <paramref name="applyTransition"/> and its audit entry under a fresh
    /// correlation ID scope, so every log line produced while handling this specific transition —
    /// and nothing else — carries the same <c>CorrelationId</c> property.</summary>
    private async Task TransitionAsync(Instant occurredAtUtc, Action applyTransition, CancellationToken cancellationToken)
    {
        using IDisposable scope = correlationIdAccessor.Push(CorrelationId.New());
        applyTransition();
        await AppendBotStateAuditEntryAsync(occurredAtUtc, cancellationToken).ConfigureAwait(false);
    }

    private async Task AppendBotStateAuditEntryAsync(Instant occurredAtUtc, CancellationToken cancellationToken)
    {
        string payload = JsonSerializer.Serialize(new { BotState = botStateMachine.State.ToString() });
        await auditLogRepository.AppendAsync("BotStateTransition", payload, occurredAtUtc, cancellationToken).ConfigureAwait(false);
    }

    private async Task SampleResourcesAsync(Instant now, CancellationToken cancellationToken)
    {
        ResourceSnapshot snapshot = await resourceMonitor.CaptureAsync(now, cancellationToken).ConfigureAwait(false);
        resourceSnapshotTracker.Update(snapshot);
        LogResourceSnapshot(logger, snapshot.CpuUsagePercent, snapshot.WorkingSetBytes, snapshot.DiskFreeBytes);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Worker running; bot state machine transitioned to Running.")]
    private static partial void LogRunning(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Worker heartbeat at {UtcNow:O}; bot state {BotState}.")]
    private static partial void LogHeartbeat(ILogger logger, DateTimeOffset utcNow, BotOperationalState botState);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Resource snapshot: CPU {CpuUsagePercent:0.##}%, working set {WorkingSetBytes} bytes, disk free {DiskFreeBytes} bytes.")]
    private static partial void LogResourceSnapshot(ILogger logger, decimal cpuUsagePercent, long workingSetBytes, long diskFreeBytes);

    [LoggerMessage(Level = LogLevel.Information, Message = "Clean shutdown marker recorded.")]
    private static partial void LogCleanShutdown(ILogger logger);
}
