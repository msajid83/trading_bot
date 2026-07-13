namespace TradingBot.Contracts.Ipc;

/// <summary>One trade marker to overlay on the chart — currently never populated (see
/// <see cref="ChartResponse.TradeMarkersAvailable"/>), but structurally complete so a future
/// stage that adds persisted trade history only needs to populate this, not design it.</summary>
public sealed record TradeMarkerDto
{
    public required DateTimeOffset OccurredAtUtc { get; init; }

    public required string Side { get; init; }

    public required decimal Price { get; init; }
}
