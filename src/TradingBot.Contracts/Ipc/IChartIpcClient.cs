namespace TradingBot.Contracts.Ipc;

/// <summary>Abstraction over the chart-query IPC call, letting the Desktop's view models be unit
/// tested with a fake instead of a real named pipe connection.</summary>
public interface IChartIpcClient
{
    public Task<ChartResponse> GetChartAsync(ChartRequest request, TimeSpan timeout, CancellationToken cancellationToken);
}
