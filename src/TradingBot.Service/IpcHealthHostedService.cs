using TradingBot.Contracts.Ipc;
using TradingBot.Domain.Bot;

namespace TradingBot.Service;

/// <summary>
/// Hosts the health-status named-pipe server for the lifetime of the Service, answering each
/// <see cref="HealthStatusRequest"/> from the current, live <see cref="BotStateMachine"/> state
/// (injected as a singleton shared with <see cref="Worker"/>) plus startup-recovery and uptime
/// facts.
/// </summary>
public sealed partial class IpcHealthHostedService(
    BotStateMachine botStateMachine,
    TimeProvider timeProvider,
    StartupMarker startupMarker,
    ILogger<IpcHealthHostedService> logger,
    StartupRecoveryInfo startupRecoveryInfo)
    : BackgroundService
{
    private static readonly string ServiceVersion =
        typeof(IpcHealthHostedService).Assembly.GetName().Version?.ToString() ?? "unknown";

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var server = new HealthIpcServer(HandleRequestAsync, ex => LogConnectionError(logger, ex));
        return server.RunAsync(stoppingToken);
    }

    private Task<HealthStatusResponse> HandleRequestAsync(HealthStatusRequest request, CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        BotOperationalState state = botStateMachine.State;

        var response = new HealthStatusResponse
        {
            BotState = state.ToString(),
            IsHealthy = state is BotOperationalState.Running or BotOperationalState.Paused,
            // Both endpoints of this subtraction come from the same TimeProvider (rather than
            // one from DateTimeOffset.UtcNow and one from TimeProvider), or the two clock
            // sources' sub-millisecond skew can otherwise make freshly-started uptime read as a
            // tiny negative number.
            UptimeSeconds = (now - startupMarker.StartedAtUtc.Value).TotalSeconds,
            ProcessId = Environment.ProcessId,
            RecoveredFromUncleanShutdown = startupRecoveryInfo.RecoveredFromUncleanShutdown,
            ServiceVersion = ServiceVersion,
            TimestampUtc = now,
        };

        return Task.FromResult(response);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "IPC connection error while serving a health request.")]
    private static partial void LogConnectionError(ILogger logger, Exception exception);
}
