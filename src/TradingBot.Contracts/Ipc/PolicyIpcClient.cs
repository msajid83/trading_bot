using System.IO.Pipes;

namespace TradingBot.Contracts.Ipc;

/// <summary>Default <see cref="IPolicyIpcClient"/>: connects to the Service's named pipe, sends
/// one <see cref="PolicyRequest"/>, and reads back one <see cref="PolicyResponse"/>.</summary>
public sealed class PolicyIpcClient(string pipeName = IpcPipeNames.Policy) : IPolicyIpcClient
{
    public async Task<PolicyResponse> SendAsync(PolicyRequest request, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);

        using CancellationTokenSource timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        try
        {
            await pipe.ConnectAsync(timeoutSource.Token).ConfigureAwait(false);
            await IpcFraming.WriteMessageAsync(pipe, request, timeoutSource.Token).ConfigureAwait(false);
            return await IpcFraming.ReadMessageAsync<PolicyResponse>(pipe, timeoutSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"Timed out after {timeout} waiting for the TradingBot Service to respond.");
        }
    }
}
