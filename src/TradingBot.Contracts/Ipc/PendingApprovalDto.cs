namespace TradingBot.Contracts.Ipc;

/// <summary>One risk-approved trade intent awaiting operator sign-off in the approval queue.</summary>
public sealed record PendingApprovalDto
{
    public required Guid TradeIntentId { get; init; }

    public required string StrategyName { get; init; }

    public required string Symbol { get; init; }

    public required string Side { get; init; }

    public required decimal RequestedQuantity { get; init; }

    public required string Rationale { get; init; }

    public required DateTimeOffset CreatedAtUtc { get; init; }
}
