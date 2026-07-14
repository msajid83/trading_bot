using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

namespace TradingBot.Contracts.Ipc;

/// <summary>Listens on the live-gating named pipe — same transport shape as
/// <see cref="TradeControlIpcServer"/>/<see cref="AlertsIpcServer"/>.</summary>
public sealed class LiveGatingIpcServer
{
    private readonly Func<LiveGatingRequest, CancellationToken, Task<LiveGatingResponse>> _handler;
    private readonly Action<Exception>? _onConnectionError;
    private readonly string _pipeName;
    private readonly PipeSecurity _pipeSecurity;
    private int _instancesCreated;

    public LiveGatingIpcServer(
        Func<LiveGatingRequest, CancellationToken, Task<LiveGatingResponse>> handler,
        Action<Exception>? onConnectionError = null,
        string pipeName = IpcPipeNames.LiveGating)
    {
        _handler = handler;
        _onConnectionError = onConnectionError;
        _pipeName = pipeName;

        using WindowsIdentity currentIdentity = WindowsIdentity.GetCurrent();
        SecurityIdentifier currentUser = currentIdentity.User
            ?? throw new InvalidOperationException("Current Windows identity has no security identifier.");

        _pipeSecurity = new PipeSecurity();
        _pipeSecurity.AddAccessRule(new PipeAccessRule(
            currentUser, PipeAccessRights.ReadWrite | PipeAccessRights.CreateNewInstance, AccessControlType.Allow));
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            NamedPipeServerStream pipe = CreatePipe();

            try
            {
                await pipe.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                pipe.Dispose();
                return;
            }

            _ = HandleConnectionAsync(pipe, cancellationToken);
        }
    }

    private async Task HandleConnectionAsync(NamedPipeServerStream pipe, CancellationToken cancellationToken)
    {
        using (pipe)
        {
            try
            {
                LiveGatingRequest request = await IpcFraming.ReadMessageAsync<LiveGatingRequest>(pipe, cancellationToken).ConfigureAwait(false);
                LiveGatingResponse response = await _handler(request, cancellationToken).ConfigureAwait(false);
                await IpcFraming.WriteMessageAsync(pipe, response, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or EndOfStreamException or InvalidOperationException)
            {
                _onConnectionError?.Invoke(ex);
            }
        }
    }

    private NamedPipeServerStream CreatePipe()
    {
        bool isFirstInstance = Interlocked.Increment(ref _instancesCreated) == 1;

        return isFirstInstance
            ? NamedPipeServerStreamAcl.Create(
                _pipeName,
                PipeDirection.InOut,
                NamedPipeServerStream.MaxAllowedServerInstances,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous,
                inBufferSize: 0,
                outBufferSize: 0,
                pipeSecurity: _pipeSecurity)
            : new NamedPipeServerStream(
                _pipeName,
                PipeDirection.InOut,
                NamedPipeServerStream.MaxAllowedServerInstances,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous);
    }
}
