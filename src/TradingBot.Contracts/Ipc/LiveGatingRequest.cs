namespace TradingBot.Contracts.Ipc;

/// <summary>
/// One request on the live-gating channel — <c>"RequestUnlock"</c>, <c>"RevokeUnlock"</c>,
/// <c>"GetUnlockStatus"</c>, <c>"GetRolloutReadiness"</c> — the same one-pipe,
/// operation-discriminated shape <c>TradeControlRequest</c>/<c>PolicyRequest</c> already
/// established.
/// </summary>
public sealed record LiveGatingRequest
{
    public Guid CorrelationId { get; init; } = Guid.NewGuid();

    public required string Operation { get; init; }

    /// <summary>Stable subject identifier (a Windows SID) the action is performed as — every
    /// operation is authorized against this subject's currently assigned role.</summary>
    public required string SubjectId { get; init; }

    public required string SubjectDisplayName { get; init; }

    // ---- RequestUnlock ----

    public int? DurationMinutes { get; init; }

    public string Reason { get; init; } = string.Empty;
}
