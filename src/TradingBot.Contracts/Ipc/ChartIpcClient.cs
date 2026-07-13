using System.IO.Pipes;

namespace TradingBot.Contracts.Ipc;

/// <summary>Default <see cref="IChartIpcClient"/>: connects to the Service's named pipe, sends a
/// <see cref="ChartRequest"/>, and reads back a <see cref="ChartResponse"/>.</summary>
public sealed class ChartIpcClient(string pipeName = IpcPipeNames.Chart) : IChartIpcClient
{
    public async Task<ChartResponse> GetChartAsync(ChartRequest request, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);

        using CancellationTokenSource timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        try
        {
            await pipe.ConnectAsync(timeoutSource.Token).ConfigureAwait(false);
            await IpcFraming.WriteMessageAsync(pipe, request, timeoutSource.Token).ConfigureAwait(false);
            return await IpcFraming.ReadMessageAsync<ChartResponse>(pipe, timeoutSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"Timed out after {timeout} waiting for the TradingBot Service to respond.");
        }
    }
}
