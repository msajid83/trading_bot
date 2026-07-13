namespace TradingBot.Contracts.Ipc;

/// <summary>One request on the alerts/reports channel — <c>"GetRecentAlerts"</c> or
/// <c>"GenerateReport"</c>, the same one-pipe, operation-discriminated shape
/// <c>PolicyRequest</c>/<c>TradeControlRequest</c> already established.</summary>
public sealed record AlertsRequest
{
    public Guid CorrelationId { get; init; } = Guid.NewGuid();

    public required string Operation { get; init; }
}
