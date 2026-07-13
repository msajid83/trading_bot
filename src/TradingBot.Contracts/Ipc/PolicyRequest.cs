namespace TradingBot.Contracts.Ipc;

/// <summary>
/// One request on the policy channel — a single request/response shape covers all three
/// operations (query the current snapshot, apply an operator override, roll back to a prior
/// version) via <see cref="Operation"/>, rather than three separate pipes, since they share the
/// same "return a snapshot or an error" response shape and are never issued concurrently by one
/// operator action.
/// </summary>
public sealed record PolicyRequest
{
    public Guid CorrelationId { get; init; } = Guid.NewGuid();

    /// <summary>One of <c>"Query"</c>, <c>"ApplyOverride"</c>, or <c>"Rollback"</c>.</summary>
    public required string Operation { get; init; }

    // ---- ApplyOverride fields — null means "no opinion, defer to the layer beneath" ----

    public bool? LiveTradingEnabled { get; init; }

    public bool? FuturesEnabled { get; init; }

    public decimal? RiskPerTradePercent { get; init; }

    public decimal? MaxDailyLossPercent { get; init; }

    public int? MaxOpenPositions { get; init; }

    public decimal? MaxOrderNotional { get; init; }

    public IReadOnlyList<string>? AllowedSymbols { get; init; }

    // ---- Rollback field ----

    public int? RollbackTargetVersion { get; init; }

    // ---- Shared audit fields for ApplyOverride/Rollback ----

    public string ChangedBy { get; init; } = "desktop:operator";

    public string Reason { get; init; } = string.Empty;
}
