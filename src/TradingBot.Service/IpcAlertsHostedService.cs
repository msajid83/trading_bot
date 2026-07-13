using TradingBot.Application.Diagnostics;
using TradingBot.Application.Notifications;
using TradingBot.Contracts.Ipc;
using TradingBot.Domain.Alerts;
using TradingBot.Domain.Primitives;

namespace TradingBot.Service;

/// <summary>
/// Hosts the alerts/reports named-pipe server for the lifetime of the Service.
/// <c>"GetRecentAlerts"</c> reflects the real, currently-recorded <see cref="AlertHistory"/> — the
/// same "honest, minimal contract" convention every other panel in this codebase already follows.
/// <c>"GenerateReport"</c> always reports unavailable: no live orchestration loop or persisted
/// trade history exists anywhere in this codebase yet (the same gap ADR 0032/0033/0034 already
/// documented), so there is nothing real to build a <c>Domain.Reporting.PerformanceReport</c>
/// from — the report-building engine itself is real and fully tested directly against
/// <c>Reporting.PerformanceReportBuilder</c>, it simply has nothing live to feed it yet.
/// </summary>
public sealed partial class IpcAlertsHostedService(
    AlertHistory alertHistory,
    ILogger<IpcAlertsHostedService> logger,
    ICorrelationIdAccessor correlationIdAccessor)
    : BackgroundService
{
    private const string ReportUnavailableReason =
        "No live orchestration loop or persisted trade history exists in this build, so there is nothing to report on yet.";

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var server = new AlertsIpcServer(HandleRequestAsync, ex => LogConnectionError(logger, ex));
        return server.RunAsync(stoppingToken);
    }

    private Task<AlertsResponse> HandleRequestAsync(AlertsRequest request, CancellationToken cancellationToken)
    {
        using IDisposable scope = correlationIdAccessor.Push(CorrelationId.From(request.CorrelationId));
        LogHandlingRequest(logger, request.Operation);

        AlertsResponse response = request.Operation switch
        {
            "GetRecentAlerts" => new AlertsResponse { Success = true, Alerts = [.. alertHistory.GetRecent().Select(MapAlert)] },
            "GenerateReport" => new AlertsResponse { Success = true, ReportAvailable = false, ReportUnavailableReason = ReportUnavailableReason },
            _ => new AlertsResponse { Success = false, ErrorMessage = $"Unknown operation '{request.Operation}'." },
        };

        return Task.FromResult(response);
    }

    private static AlertDto MapAlert(Alert alert) => new()
    {
        Id = alert.Id.Value,
        Severity = alert.Severity.ToString(),
        Category = alert.Category.ToString(),
        Title = alert.Title,
        Message = alert.Message,
        OccurredAtUtc = alert.OccurredAtUtc.Value,
    };

    [LoggerMessage(Level = LogLevel.Debug, Message = "Handling an alerts IPC request: {Operation}.")]
    private static partial void LogHandlingRequest(ILogger logger, string operation);

    [LoggerMessage(Level = LogLevel.Warning, Message = "IPC connection error while serving an alerts request.")]
    private static partial void LogConnectionError(ILogger logger, Exception exception);
}
