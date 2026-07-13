namespace TradingBot.Contracts.Ipc;

/// <summary>Abstraction over the trade-control IPC call, letting the Desktop's view models be
/// unit tested with a fake instead of a real named pipe connection.</summary>
public interface ITradeControlIpcClient
{
    public Task<TradeControlResponse> SendAsync(TradeControlRequest request, TimeSpan timeout, CancellationToken cancellationToken);
}
