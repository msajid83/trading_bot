using TradingBot.Application.Diagnostics;
using TradingBot.Contracts.Ipc;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Service;

/// <summary>
/// Hosts the health-status named-pipe server for the lifetime of the Service, answering each
/// <see cref="HealthStatusRequest"/> from the current, live <see cref="BotStateMachine"/> state
/// (injected as a singleton shared with <see cref="Worker"/>) plus startup-recovery, uptime,
/// readiness, liveness, and resource-usage facts.
/// </summary>
public sealed partial class IpcHealthHostedService(
    BotStateMachine botStateMachine,
    TimeProvider timeProvider,
    StartupMarker startupMarker,
    ILogger<IpcHealthHostedService> logger,
    StartupRecoveryInfo startupRecoveryInfo,
    ICorrelationIdAccessor correlationIdAccessor,
    ReadinessService readinessService,
    HeartbeatTracker heartbeatTracker,
    IResourceMonitor resourceMonitor,
    ResourceSnapshotTracker resourceSnapshotTracker)
    : BackgroundService
{
    private static readonly string ServiceVersion =
        typeof(IpcHealthHostedService).Assembly.GetName().Version?.ToString() ?? "unknown";

    private static readonly TimeSpan LivenessStaleAfter = TimeSpan.FromSeconds(30);

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var server = new HealthIpcServer(HandleRequestAsync, ex => LogConnectionError(logger, ex));
        return server.RunAsync(stoppingToken);
    }

    private async Task<HealthStatusResponse> HandleRequestAsync(HealthStatusRequest request, CancellationToken cancellationToken)
    {
        using IDisposable scope = correlationIdAccessor.Push(CorrelationId.From(request.CorrelationId));
        LogHandlingRequest(logger);

        DateTimeOffset nowOffset = timeProvider.GetUtcNow();
        Instant now = Instant.FromUtc(nowOffset);
        BotOperationalState state = botStateMachine.State;

        ReadinessReport readiness = await readinessService.GetReadinessAsync(cancellationToken).ConfigureAwait(false);
        LivenessStatus liveness = heartbeatTracker.GetLiveness(now, LivenessStaleAfter);
        ResourceSnapshot resources = resourceSnapshotTracker.Latest
            ?? await resourceMonitor.CaptureAsync(now, cancellationToken).ConfigureAwait(false);

        var response = new HealthStatusResponse
        {
            BotState = state.ToString(),
            IsHealthy = state is BotOperationalState.Running or BotOperationalState.Paused,
            // Both endpoints of this subtraction come from the same TimeProvider (rather than
            // one from DateTimeOffset.UtcNow and one from TimeProvider), or the two clock
            // sources' sub-millisecond skew can otherwise make freshly-started uptime read as a
            // tiny negative number.
            UptimeSeconds = (nowOffset - startupMarker.StartedAtUtc.Value).TotalSeconds,
            ProcessId = Environment.ProcessId,
            RecoveredFromUncleanShutdown = startupRecoveryInfo.RecoveredFromUncleanShutdown,
            ServiceVersion = ServiceVersion,
            TimestampUtc = nowOffset,
            CorrelationId = request.CorrelationId,
            IsLive = liveness.IsLive,
            IsReady = readiness.IsReady,
            ReadinessChecks = [.. readiness.Checks.Select(c => new ReadinessCheckDto
            {
                Name = c.Name,
                Status = c.Status.ToString(),
                Detail = c.Detail,
            })],
            CpuUsagePercent = (double)resources.CpuUsagePercent,
            WorkingSetBytes = resources.WorkingSetBytes,
            DiskFreeBytes = resources.DiskFreeBytes,
            DiskTotalBytes = resources.DiskTotalBytes,
        };

        return response;
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Handling a health IPC request.")]
    private static partial void LogHandlingRequest(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "IPC connection error while serving a health request.")]
    private static partial void LogConnectionError(ILogger logger, Exception exception);
}
