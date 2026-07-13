using System.IO.Pipes;

namespace TradingBot.Contracts.Ipc;

/// <summary>Default <see cref="IAlertsIpcClient"/>: connects to the Service's named pipe, sends
/// one <see cref="AlertsRequest"/>, and reads back one <see cref="AlertsResponse"/>.</summary>
public sealed class AlertsIpcClient(string pipeName = IpcPipeNames.Alerts) : IAlertsIpcClient
{
    public async Task<AlertsResponse> SendAsync(AlertsRequest request, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);

        using CancellationTokenSource timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        try
        {
            await pipe.ConnectAsync(timeoutSource.Token).ConfigureAwait(false);
            await IpcFraming.WriteMessageAsync(pipe, request, timeoutSource.Token).ConfigureAwait(false);
            return await IpcFraming.ReadMessageAsync<AlertsResponse>(pipe, timeoutSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"Timed out after {timeout} waiting for the TradingBot Service to respond.");
        }
    }
}
