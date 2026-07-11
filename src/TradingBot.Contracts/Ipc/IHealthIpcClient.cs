namespace TradingBot.Contracts.Ipc;

/// <summary>Abstraction over the health-query IPC call, letting the Desktop's view models be
/// unit tested with a fake instead of a real named pipe connection.</summary>
public interface IHealthIpcClient
{
    public Task<HealthStatusResponse> GetHealthStatusAsync(TimeSpan timeout, CancellationToken cancellationToken);
}
