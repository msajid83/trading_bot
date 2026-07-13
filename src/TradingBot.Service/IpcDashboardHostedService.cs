using TradingBot.Application.Account;
using TradingBot.Application.Dashboard;
using TradingBot.Application.Diagnostics;
using TradingBot.Contracts.Ipc;
using TradingBot.Domain.Account;
using TradingBot.Domain.Primitives;

namespace TradingBot.Service;

/// <summary>
/// Hosts the dashboard-snapshot named-pipe server for the lifetime of the Service, mapping
/// <see cref="DashboardSnapshotService"/>'s Application-level result onto the wire DTO — the same
/// separation <see cref="IpcHealthHostedService"/> already keeps between
/// <c>ReadinessService</c>'s Domain/Application result and <see cref="HealthStatusResponse"/>.
/// </summary>
public sealed partial class IpcDashboardHostedService(
    DashboardSnapshotService dashboardSnapshotService,
    ILogger<IpcDashboardHostedService> logger,
    ICorrelationIdAccessor correlationIdAccessor)
    : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var server = new DashboardIpcServer(HandleRequestAsync, ex => LogConnectionError(logger, ex));
        return server.RunAsync(stoppingToken);
    }

    private async Task<DashboardSnapshotResponse> HandleRequestAsync(
        DashboardSnapshotRequest request, CancellationToken cancellationToken)
    {
        using IDisposable scope = correlationIdAccessor.Push(CorrelationId.From(request.CorrelationId));
        LogHandlingRequest(logger);

        DashboardSnapshot snapshot = await dashboardSnapshotService.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);

        return new DashboardSnapshotResponse
        {
            BotState = snapshot.BotState.ToString(),
            OperatingMode = snapshot.OperatingMode.ToString(),
            UptimeSeconds = snapshot.UptimeSeconds,
            IsLive = snapshot.IsLive,
            IsReady = snapshot.IsReady,
            TimestampUtc = DateTimeOffset.UtcNow,
            CorrelationId = request.CorrelationId,

            BalancesAvailable = snapshot.BalancesAvailable,
            BalancesUnavailableReason = snapshot.BalancesUnavailableReason,
            Balances = [.. snapshot.Balances.Select(MapBalance)],

            ExposureAvailable = false,
            ExposureUnavailableReason = DashboardSnapshot.NoLiveOrchestrationReason,

            PnlAvailable = false,
            PnlUnavailableReason = DashboardSnapshot.NoLiveOrchestrationReason,

            ScannerAvailable = snapshot.ScannerAvailable,
            ScannerUnavailableReason = snapshot.ScannerUnavailableReason,
            Scanner = [.. snapshot.Scanner.Select(MapScannerEntry)],

            DataQualityAvailable = snapshot.ScannerAvailable,
            DataQualityUnavailableReason = snapshot.ScannerUnavailableReason,

            RegimeAvailable = false,
            RegimeUnavailableReason = "Regime classification needs an indicator-evidence pipeline not yet wired into the Service.",

            SignalsAvailable = false,
            SignalsUnavailableReason = "Signal scoring needs the signal registry wired to a live evaluation loop not yet running.",

            RejectedOpportunitiesAvailable = false,
            RejectedOpportunitiesUnavailableReason = DashboardSnapshot.NoLiveOrchestrationReason,

            BreakersAvailable = false,
            BreakersUnavailableReason = DashboardSnapshot.NoLiveOrchestrationReason,
        };
    }

    private static BalanceDto MapBalance(AccountBalance balance) =>
        new() { Asset = balance.Asset.Value, Free = balance.Free, Locked = balance.Locked };

    private static ScannerEntryDto MapScannerEntry(ScannerSnapshotEntry entry) => new()
    {
        Symbol = entry.Symbol.Value,
        LastPrice = entry.LastPrice,
        PriceChangePercent = entry.PriceChangePercent,
        VolumeSum = entry.VolumeSum,
        LastCandleAgeSeconds = entry.LastCandleAge.TotalSeconds,
        IsStale = entry.IsStale,
    };

    [LoggerMessage(Level = LogLevel.Debug, Message = "Handling a dashboard IPC request.")]
    private static partial void LogHandlingRequest(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "IPC connection error while serving a dashboard request.")]
    private static partial void LogConnectionError(ILogger logger, Exception exception);
}
