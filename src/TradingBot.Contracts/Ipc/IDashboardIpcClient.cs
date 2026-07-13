namespace TradingBot.Contracts.Ipc;

/// <summary>Abstraction over the dashboard-query IPC call, letting the Desktop's view models be
/// unit tested with a fake instead of a real named pipe connection.</summary>
public interface IDashboardIpcClient
{
    public Task<DashboardSnapshotResponse> GetDashboardSnapshotAsync(TimeSpan timeout, CancellationToken cancellationToken);
}
