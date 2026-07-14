using TradingBot.Application.Diagnostics;
using TradingBot.Application.Security;
using TradingBot.Contracts.Ipc;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;

namespace TradingBot.Service;

/// <summary>
/// Hosts the live-gating named-pipe server for the lifetime of the Service. Resolves the
/// requesting subject's role via <see cref="UserDirectory"/> (fail closed: an unrecognized subject
/// is denied) and authorizes <c>RequestUnlock</c> against <see cref="Permission.ActivateLiveMode"/>
/// before ever calling <see cref="LiveTradingUnlockService"/> — the same "authorization happens
/// once, in the hosted service" separation <see cref="IpcTradeControlHostedService"/> already
/// established. <c>GetRolloutReadiness</c> always reports unavailable: no live walk-forward,
/// paper-trading, Testnet-soak, or shadow-mode history exists anywhere in this codebase yet, the
/// same honest-minimal-contract gap ADR 0032 onward has consistently documented.
/// </summary>
public sealed partial class IpcLiveGatingHostedService(
    LiveTradingUnlockService unlockService,
    AuthorizationService authorizationService,
    UserDirectory userDirectory,
    IMachineIdentityProvider machineIdentityProvider,
    TimeProvider timeProvider,
    ILogger<IpcLiveGatingHostedService> logger,
    ICorrelationIdAccessor correlationIdAccessor)
    : BackgroundService
{
    private const string ReadinessUnavailableReason =
        "No live walk-forward, paper-trading, Testnet-soak, or shadow-mode history exists in this build yet, so there is nothing to evaluate.";

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var server = new LiveGatingIpcServer(HandleRequestAsync, ex => LogConnectionError(logger, ex));
        return server.RunAsync(stoppingToken);
    }

    private async Task<LiveGatingResponse> HandleRequestAsync(LiveGatingRequest request, CancellationToken cancellationToken)
    {
        using IDisposable scope = correlationIdAccessor.Push(CorrelationId.From(request.CorrelationId));
        LogHandlingRequest(logger, request.Operation);

        Instant now = Instant.FromUtc(timeProvider.GetUtcNow());

        if (request.Operation == "GetRolloutReadiness")
        {
            return new LiveGatingResponse
            {
                Success = true, ReadinessReportAvailable = false, ReadinessReportUnavailableReason = ReadinessUnavailableReason,
            };
        }

        if (!TryResolveSubject(request, out UserIdentity subject, out string? subjectError))
        {
            return new LiveGatingResponse { Success = false, ErrorMessage = subjectError };
        }

        string machineId = machineIdentityProvider.GetMachineId();

        if (request.Operation == "RequestUnlock")
        {
            AuthorizationDecision decision = authorizationService.Authorize(subject, Permission.ActivateLiveMode, now);

            if (!decision.IsGranted)
            {
                return new LiveGatingResponse { Success = false, ErrorMessage = decision.Reason };
            }
        }

        try
        {
            return request.Operation switch
            {
                "RequestUnlock" => HandleRequestUnlock(request, subject, machineId, now),
                "RevokeUnlock" => await HandleRevokeAsync(request, now, cancellationToken).ConfigureAwait(false),
                "GetUnlockStatus" => HandleGetUnlockStatus(machineId, now),
                _ => new LiveGatingResponse { Success = false, ErrorMessage = $"Unknown operation '{request.Operation}'." },
            };
        }
        catch (InvalidOperationException ex)
        {
            return new LiveGatingResponse { Success = false, ErrorMessage = ex.Message };
        }
    }

    private bool TryResolveSubject(LiveGatingRequest request, out UserIdentity subject, out string? error)
    {
        Role? role = userDirectory.Resolve(request.SubjectId);

        if (role is null)
        {
            subject = null!;
            error = $"'{request.SubjectDisplayName}' is not an onboarded user — an Owner must assign a role first.";
            return false;
        }

        subject = UserIdentity.Create(request.SubjectId, request.SubjectDisplayName, role.Value);
        error = null;
        return true;
    }

    private LiveGatingResponse HandleRequestUnlock(LiveGatingRequest request, UserIdentity subject, string machineId, Instant now)
    {
        if (request.DurationMinutes is not { } minutes || minutes <= 0)
        {
            return new LiveGatingResponse { Success = false, ErrorMessage = "DurationMinutes is required and must be positive for RequestUnlock." };
        }

        string reason = string.IsNullOrWhiteSpace(request.Reason) ? "Live trading unlock requested by operator." : request.Reason;
        MachineBoundUnlock unlock = unlockService.RequestUnlock(subject, machineId, TimeSpan.FromMinutes(minutes), reason, now);

        return new LiveGatingResponse
        {
            Success = true, IsUnlocked = true, UnlockExpiresAtUtc = unlock.ExpiresAtUtc.Value, UnlockIssuedToDisplayName = unlock.IssuedTo.DisplayName,
        };
    }

    private async Task<LiveGatingResponse> HandleRevokeAsync(LiveGatingRequest request, Instant now, CancellationToken cancellationToken)
    {
        string reason = string.IsNullOrWhiteSpace(request.Reason) ? "Revoked by operator." : request.Reason;
        await unlockService.RevokeAsync(reason, now, cancellationToken).ConfigureAwait(false);
        return new LiveGatingResponse { Success = true, IsUnlocked = false };
    }

    private LiveGatingResponse HandleGetUnlockStatus(string machineId, Instant now)
    {
        bool isUnlocked = unlockService.IsCurrentlyUnlocked(machineId, now);
        MachineBoundUnlock? current = unlockService.Current;

        return new LiveGatingResponse
        {
            Success = true,
            IsUnlocked = isUnlocked,
            UnlockExpiresAtUtc = isUnlocked ? current?.ExpiresAtUtc.Value : null,
            UnlockIssuedToDisplayName = isUnlocked ? current?.IssuedTo.DisplayName : null,
        };
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Handling a live-gating IPC request: {Operation}.")]
    private static partial void LogHandlingRequest(ILogger logger, string operation);

    [LoggerMessage(Level = LogLevel.Warning, Message = "IPC connection error while serving a live-gating request.")]
    private static partial void LogConnectionError(ILogger logger, Exception exception);
}
