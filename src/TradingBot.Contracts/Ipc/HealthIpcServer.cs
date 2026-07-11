using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

namespace TradingBot.Contracts.Ipc;

/// <summary>
/// Listens on the health-status named pipe and answers each connection with whatever handler
/// the caller (the Service's composition root) supplies — this type owns the transport (pipe
/// creation, access control, framing, accept loop); it has no opinion on what a health response
/// actually contains.
/// </summary>
/// <remarks>
/// The pipe's access control restricts connections to the current Windows user only — the
/// "authenticated local IPC" requirement from docs_governance/05_Security_Standards.md is
/// satisfied by the OS enforcing this ACL on the pipe handle itself, not by an
/// application-level credential exchange. If the Service is ever installed to run as a
/// different account than the interactive Desktop user (stage 40's installer), this ACL must be
/// revisited; that is out of scope for this stage.
/// </remarks>
public sealed class HealthIpcServer
{
    private readonly Func<HealthStatusRequest, CancellationToken, Task<HealthStatusResponse>> _handler;
    private readonly Action<Exception>? _onConnectionError;
    private readonly string _pipeName;
    private readonly PipeSecurity _pipeSecurity;
    private int _instancesCreated;

    public HealthIpcServer(
        Func<HealthStatusRequest, CancellationToken, Task<HealthStatusResponse>> handler,
        Action<Exception>? onConnectionError = null,
        string pipeName = IpcPipeNames.Health)
    {
        _handler = handler;
        _onConnectionError = onConnectionError;
        _pipeName = pipeName;

        // Built once (not per accept-loop iteration): the ACL never changes at runtime, and
        // WindowsIdentity.GetCurrent() allocates a token handle that should be disposed, not
        // reacquired on every loop pass.
        using WindowsIdentity currentIdentity = WindowsIdentity.GetCurrent();
        SecurityIdentifier currentUser = currentIdentity.User
            ?? throw new InvalidOperationException("Current Windows identity has no security identifier.");

        // CreateNewInstance is required in addition to ReadWrite: once an explicit DACL is set
        // on a named pipe, opening any instance *after* the first needs FILE_CREATE_PIPE_INSTANCE
        // access against that DACL, or Windows denies it — ReadWrite alone is enough to use an
        // already-open pipe but not enough to open another instance of one that already exists.
        _pipeSecurity = new PipeSecurity();
        _pipeSecurity.AddAccessRule(new PipeAccessRule(
            currentUser, PipeAccessRights.ReadWrite | PipeAccessRights.CreateNewInstance, AccessControlType.Allow));
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            // Deliberately NOT a `using` declaration here: this variable's scope is the loop
            // body, so a `using` on it would dispose the pipe — closing the connection out from
            // under the in-flight handler — the instant this iteration ends, regardless of
            // whether HandleConnectionAsync has finished reading/writing yet.
            // HandleConnectionAsync is the sole owner of disposal via its own `using (pipe)`.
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

            // Each connection is handled independently so one slow or misbehaving client can't
            // block the accept loop from serving the next connection.
            _ = HandleConnectionAsync(pipe, cancellationToken);
        }
    }

    private async Task HandleConnectionAsync(NamedPipeServerStream pipe, CancellationToken cancellationToken)
    {
        using (pipe)
        {
            try
            {
                HealthStatusRequest request = await IpcFraming.ReadMessageAsync<HealthStatusRequest>(pipe, cancellationToken)
                    .ConfigureAwait(false);
                HealthStatusResponse response = await _handler(request, cancellationToken).ConfigureAwait(false);
                await IpcFraming.WriteMessageAsync(pipe, response, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or EndOfStreamException or InvalidOperationException)
            {
                // A client disconnecting mid-request, or sending a malformed/oversized frame,
                // must not bring down the whole accept loop — but it is not silently ignored
                // either; the caller-supplied callback (wired to the Service's ILogger) sees it.
                _onConnectionError?.Invoke(ex);
            }
        }
    }

    /// <summary>
    /// Only the pipe's first instance sets the explicit <see cref="PipeSecurity"/>; every
    /// instance after that is created through the plain, non-ACL constructor and inherits the
    /// security descriptor the first instance already established for this pipe name (which now
    /// includes <see cref="PipeAccessRights.CreateNewInstance"/>, so opening those later
    /// instances is actually permitted).
    /// </summary>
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
