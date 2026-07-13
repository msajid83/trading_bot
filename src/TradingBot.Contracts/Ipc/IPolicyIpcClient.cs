namespace TradingBot.Contracts.Ipc;

/// <summary>Abstraction over the policy-settings IPC call, letting the Desktop's view models be
/// unit tested with a fake instead of a real named pipe connection.</summary>
public interface IPolicyIpcClient
{
    public Task<PolicyResponse> SendAsync(PolicyRequest request, TimeSpan timeout, CancellationToken cancellationToken);
}
