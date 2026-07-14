using System.IO.Pipes;

namespace TradingBot.Contracts.Ipc;

/// <summary>Default <see cref="ILiveGatingIpcClient"/>: connects to the Service's named pipe,
/// sends one <see cref="LiveGatingRequest"/>, and reads back one <see cref="LiveGatingResponse"/>.</summary>
public sealed class LiveGatingIpcClient(string pipeName = IpcPipeNames.LiveGating) : ILiveGatingIpcClient
{
    public async Task<LiveGatingResponse> SendAsync(LiveGatingRequest request, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);

        using CancellationTokenSource timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        try
        {
            await pipe.ConnectAsync(timeoutSource.Token).ConfigureAwait(false);
            await IpcFraming.WriteMessageAsync(pipe, request, timeoutSource.Token).ConfigureAwait(false);
            return await IpcFraming.ReadMessageAsync<LiveGatingResponse>(pipe, timeoutSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"Timed out after {timeout} waiting for the TradingBot Service to respond.");
        }
    }
}
