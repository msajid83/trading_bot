using System.IO.Pipes;

namespace TradingBot.Contracts.Ipc;

/// <summary>Default <see cref="IDashboardIpcClient"/>: connects to the Service's named pipe,
/// sends a <see cref="DashboardSnapshotRequest"/>, and reads back a <see cref="DashboardSnapshotResponse"/>.</summary>
public sealed class DashboardIpcClient(string pipeName = IpcPipeNames.Dashboard) : IDashboardIpcClient
{
    public async Task<DashboardSnapshotResponse> GetDashboardSnapshotAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);

        using CancellationTokenSource timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        try
        {
            await pipe.ConnectAsync(timeoutSource.Token).ConfigureAwait(false);
            await IpcFraming.WriteMessageAsync(pipe, new DashboardSnapshotRequest(), timeoutSource.Token).ConfigureAwait(false);
            return await IpcFraming.ReadMessageAsync<DashboardSnapshotResponse>(pipe, timeoutSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The linked token fired because of CancelAfter(timeout), not the caller's token.
            throw new TimeoutException($"Timed out after {timeout} waiting for the TradingBot Service to respond.");
        }
    }
}
