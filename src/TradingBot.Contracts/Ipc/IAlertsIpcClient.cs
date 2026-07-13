namespace TradingBot.Contracts.Ipc;

/// <summary>Abstraction over the alerts/reports IPC call, letting the Desktop's view models be
/// unit tested with a fake instead of a real named pipe connection.</summary>
public interface IAlertsIpcClient
{
    public Task<AlertsResponse> SendAsync(AlertsRequest request, TimeSpan timeout, CancellationToken cancellationToken);
}
