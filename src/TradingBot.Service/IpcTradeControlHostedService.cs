using TradingBot.Application.Diagnostics;
using TradingBot.Application.Notifications;
using TradingBot.Application.Security;
using TradingBot.Application.TradeControl;
using TradingBot.Contracts.Ipc;
using TradingBot.Domain.Alerts;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;
using TradingBot.Domain.TradeIntents;

namespace TradingBot.Service;

/// <summary>
/// Hosts the trade-control named-pipe server for the lifetime of the Service, resolving the
/// requesting subject's role via <see cref="UserDirectory"/> (an unrecognized subject is denied
/// — fail closed, per <see cref="UserDirectory"/>'s own doc comment), authorizing every action
/// via <see cref="AuthorizationService"/>, and dispatching to <see cref="TradeControlService"/>
/// or <see cref="OwnerReauthenticationService"/>. No open orders/positions are tracked anywhere
/// in the Service yet (no live orchestration loop or persisted store — the same gap ADR 0032/0033
/// already documented), so <c>EmergencyStop</c> here cancels/closes an honestly empty list; the
/// mechanism is real and complete, it simply has nothing to act on yet in this build. A
/// successful emergency stop is the one genuine, live-triggered <see cref="Alert"/> in this build
/// — every other stage-34 alert source is a real but currently unfired mechanism, exactly like
/// <c>EmergencyStopResult</c> itself was for this Service before this stage wired it up.
/// </summary>
public sealed partial class IpcTradeControlHostedService(
    TradeControlService tradeControlService,
    AuthorizationService authorizationService,
    OwnerReauthenticationService reauthenticationService,
    UserDirectory userDirectory,
    BotStateMachine botStateMachine,
    NotificationDispatcher notificationDispatcher,
    TimeProvider timeProvider,
    ILogger<IpcTradeControlHostedService> logger,
    ICorrelationIdAccessor correlationIdAccessor)
    : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var server = new TradeControlIpcServer(HandleRequestAsync, ex => LogConnectionError(logger, ex));
        return server.RunAsync(stoppingToken);
    }

    private async Task<TradeControlResponse> HandleRequestAsync(TradeControlRequest request, CancellationToken cancellationToken)
    {
        using IDisposable scope = correlationIdAccessor.Push(CorrelationId.From(request.CorrelationId));
        LogHandlingRequest(logger, request.Operation);

        Instant now = Instant.FromUtc(timeProvider.GetUtcNow());

        // RequestReauthChallenge/VerifyReauthChallenge need a subject but authorize themselves
        // (the whole point of a challenge is proving identity, not requiring prior proof of it);
        // every other operation goes through the normal role + re-authentication gate first.
        if (request.Operation is "RequestReauthChallenge" or "VerifyReauthChallenge")
        {
            return await HandleReauthOperationAsync(request, now, cancellationToken).ConfigureAwait(false);
        }

        if (!TryResolveSubject(request, out UserIdentity subject, out string? subjectError))
        {
            return new TradeControlResponse { Success = false, ErrorMessage = subjectError };
        }

        Permission requiredPermission = request.Operation switch
        {
            "Pause" or "Resume" or "RejectTradeIntent" => Permission.ManageTradeExecution,
            "EmergencyStop" => Permission.EmergencyStop,
            "GetPendingApprovals" => Permission.ViewDashboard,
            "ApproveTradeIntent" => Permission.ApproveTradeIntent,
            _ => Permission.ViewDashboard,
        };

        AuthorizationDecision decision = authorizationService.Authorize(subject, requiredPermission, now);
        if (!decision.IsGranted)
        {
            return new TradeControlResponse { Success = false, ErrorMessage = decision.Reason };
        }

        try
        {
            return request.Operation switch
            {
                "Pause" => HandlePause(request, now),
                "Resume" => HandleResume(now),
                "EmergencyStop" => await HandleEmergencyStopAsync(request, now, cancellationToken).ConfigureAwait(false),
                "GetPendingApprovals" => HandleGetPendingApprovals(),
                "ApproveTradeIntent" => await HandleApproveAsync(request, now, cancellationToken).ConfigureAwait(false),
                "RejectTradeIntent" => HandleReject(request, now),
                _ => new TradeControlResponse { Success = false, ErrorMessage = $"Unknown operation '{request.Operation}'." },
            };
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or DomainException)
        {
            return new TradeControlResponse { Success = false, ErrorMessage = ex.Message };
        }
    }

    private bool TryResolveSubject(TradeControlRequest request, out UserIdentity subject, out string? error)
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

    private TradeControlResponse HandlePause(TradeControlRequest request, Instant now)
    {
        tradeControlService.Pause(now, string.IsNullOrWhiteSpace(request.Reason) ? "Paused by operator." : request.Reason);
        return new TradeControlResponse { Success = true, BotState = botStateMachine.State.ToString() };
    }

    private TradeControlResponse HandleResume(Instant now)
    {
        tradeControlService.Resume(now);
        return new TradeControlResponse { Success = true, BotState = botStateMachine.State.ToString() };
    }

    private async Task<TradeControlResponse> HandleEmergencyStopAsync(TradeControlRequest request, Instant now, CancellationToken cancellationToken)
    {
        string reason = string.IsNullOrWhiteSpace(request.Reason) ? "Emergency stop triggered by operator." : request.Reason;
        await tradeControlService.TriggerEmergencyStopAsync([], [], now, reason, cancellationToken).ConfigureAwait(false);

        Alert alert = Alert.Create(
            AlertSeverity.Critical, AlertCategory.TradeControl, dedupeKey: "EmergencyStop",
            title: "Emergency stop triggered", message: reason, now);
        await notificationDispatcher.DispatchAsync(alert, now, cancellationToken).ConfigureAwait(false);

        return new TradeControlResponse { Success = true, BotState = botStateMachine.State.ToString() };
    }

    private TradeControlResponse HandleGetPendingApprovals() => new()
    {
        Success = true,
        PendingApprovals = [.. tradeControlService.GetPendingApprovals().Select(MapPendingApproval)],
    };

    private async Task<TradeControlResponse> HandleApproveAsync(TradeControlRequest request, Instant now, CancellationToken cancellationToken)
    {
        if (request.TradeIntentId is not { } id)
        {
            return new TradeControlResponse { Success = false, ErrorMessage = "TradeIntentId is required for ApproveTradeIntent." };
        }

        await tradeControlService.ApproveAndSubmitAsync(new TradeIntentId(id), now, cancellationToken).ConfigureAwait(false);
        return new TradeControlResponse { Success = true };
    }

    private TradeControlResponse HandleReject(TradeControlRequest request, Instant now)
    {
        if (request.TradeIntentId is not { } id)
        {
            return new TradeControlResponse { Success = false, ErrorMessage = "TradeIntentId is required for RejectTradeIntent." };
        }

        tradeControlService.RejectPending(new TradeIntentId(id), now, string.IsNullOrWhiteSpace(request.Reason) ? "Rejected by operator." : request.Reason);
        return new TradeControlResponse { Success = true };
    }

    private Task<TradeControlResponse> HandleReauthOperationAsync(TradeControlRequest request, Instant now, CancellationToken cancellationToken)
    {
        if (!TryResolveSubject(request, out UserIdentity subject, out string? subjectError))
        {
            return Task.FromResult(new TradeControlResponse { Success = false, ErrorMessage = subjectError });
        }

        return request.Operation == "RequestReauthChallenge"
            ? Task.FromResult(HandleRequestReauthChallenge(request, subject, now))
            : HandleVerifyReauthChallengeAsync(request, now, cancellationToken);
    }

    private TradeControlResponse HandleRequestReauthChallenge(TradeControlRequest request, UserIdentity subject, Instant now)
    {
        if (request.ForPermission is null || !Enum.TryParse(request.ForPermission, out Permission permission))
        {
            return new TradeControlResponse { Success = false, ErrorMessage = $"'{request.ForPermission}' is not a recognized permission." };
        }

        if (!RolePermissions.Grants(subject.Role, permission))
        {
            return new TradeControlResponse { Success = false, ErrorMessage = $"Role {subject.Role} does not include {permission}." };
        }

        OwnerReauthenticationChallenge challenge = reauthenticationService.RequestChallenge(subject, permission, now);
        return new TradeControlResponse { Success = true, ChallengeId = challenge.Id };
    }

    private async Task<TradeControlResponse> HandleVerifyReauthChallengeAsync(TradeControlRequest request, Instant now, CancellationToken cancellationToken)
    {
        if (request.ChallengeId is not { } challengeId || request.SuppliedSecret is null)
        {
            return new TradeControlResponse { Success = false, ErrorMessage = "ChallengeId and SuppliedSecret are required for VerifyReauthChallenge." };
        }

        try
        {
            bool verified = await reauthenticationService
                .VerifyChallengeAsync(challengeId, request.SuppliedSecret.AsMemory(), now, cancellationToken)
                .ConfigureAwait(false);
            return new TradeControlResponse { Success = true, ChallengeVerified = verified };
        }
        catch (KeyNotFoundException ex)
        {
            return new TradeControlResponse { Success = false, ErrorMessage = ex.Message };
        }
    }

    private static PendingApprovalDto MapPendingApproval(TradeIntent intent) => new()
    {
        TradeIntentId = intent.Id.Value,
        StrategyName = intent.StrategyName,
        Symbol = intent.Symbol.Value,
        Side = intent.Side.ToString(),
        RequestedQuantity = intent.RequestedQuantity.Value,
        Rationale = intent.Rationale,
        CreatedAtUtc = intent.CreatedAtUtc.Value,
    };

    [LoggerMessage(Level = LogLevel.Debug, Message = "Handling a trade-control IPC request: {Operation}.")]
    private static partial void LogHandlingRequest(ILogger logger, string operation);

    [LoggerMessage(Level = LogLevel.Warning, Message = "IPC connection error while serving a trade-control request.")]
    private static partial void LogConnectionError(ILogger logger, Exception exception);
}
