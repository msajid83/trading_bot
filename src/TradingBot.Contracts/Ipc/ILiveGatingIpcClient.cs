namespace TradingBot.Contracts.Ipc;

/// <summary>Abstraction over the live-gating IPC call, letting the Desktop's view models be unit
/// tested with a fake instead of a real named pipe connection.</summary>
public interface ILiveGatingIpcClient
{
    public Task<LiveGatingResponse> SendAsync(LiveGatingRequest request, TimeSpan timeout, CancellationToken cancellationToken);
}
