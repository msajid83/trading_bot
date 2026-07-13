using System.IO.Pipes;

namespace TradingBot.Contracts.Ipc;

/// <summary>Default <see cref="ITradeControlIpcClient"/>: connects to the Service's named pipe,
/// sends one <see cref="TradeControlRequest"/>, and reads back one <see cref="TradeControlResponse"/>.</summary>
public sealed class TradeControlIpcClient(string pipeName = IpcPipeNames.TradeControl) : ITradeControlIpcClient
{
    public async Task<TradeControlResponse> SendAsync(TradeControlRequest request, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);

        using CancellationTokenSource timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        try
        {
            await pipe.ConnectAsync(timeoutSource.Token).ConfigureAwait(false);
            await IpcFraming.WriteMessageAsync(pipe, request, timeoutSource.Token).ConfigureAwait(false);
            return await IpcFraming.ReadMessageAsync<TradeControlResponse>(pipe, timeoutSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"Timed out after {timeout} waiting for the TradingBot Service to respond.");
        }
    }
}
