namespace TradingBot.Contracts.Ipc;

/// <summary>
/// One request on the trade-control channel. A single request/response shape covers every
/// action this stage names via <see cref="Operation"/> — <c>"Pause"</c>, <c>"Resume"</c>,
/// <c>"EmergencyStop"</c>, <c>"GetPendingApprovals"</c>, <c>"ApproveTradeIntent"</c>,
/// <c>"RejectTradeIntent"</c>, <c>"RequestReauthChallenge"</c>, <c>"VerifyReauthChallenge"</c> —
/// the same "one pipe, one discriminated request" shape <c>PolicyRequest</c> already established,
/// since every operation here shares the same subject/role identity and the same
/// success-or-error response shape.
/// </summary>
public sealed record TradeControlRequest
{
    public Guid CorrelationId { get; init; } = Guid.NewGuid();

    public required string Operation { get; init; }

    /// <summary>Stable subject identifier (a Windows SID) the action is performed as — every
    /// operation is authorized against this subject's currently assigned role.</summary>
    public required string SubjectId { get; init; }

    public required string SubjectDisplayName { get; init; }

    // ---- Pause/EmergencyStop ----

    public string Reason { get; init; } = string.Empty;

    // ---- ApproveTradeIntent / RejectTradeIntent ----

    public Guid? TradeIntentId { get; init; }

    // ---- RequestReauthChallenge ----

    /// <summary>The <c>Domain.Security.Permission</c> name the challenge is being requested for.</summary>
    public string? ForPermission { get; init; }

    // ---- VerifyReauthChallenge ----

    public Guid? ChallengeId { get; init; }

    /// <summary>Never logged or persisted — see <c>Application.Security.OwnerReauthenticationService</c>'s own contract.</summary>
    public string? SuppliedSecret { get; init; }
}
