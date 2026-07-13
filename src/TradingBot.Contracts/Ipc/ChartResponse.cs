namespace TradingBot.Contracts.Ipc;

/// <summary>
/// The chart panel's data, answered over the chart IPC channel. Candles are real, on-demand
/// historical data; trade markers are always reported unavailable — no persisted trade history
/// exists anywhere in this codebase yet (see ADR 0032's reasoning for the dashboard's exposure/
/// P&amp;L panels, which applies identically here) — rather than silently rendering an empty
/// overlay with no explanation.
/// </summary>
public sealed record ChartResponse
{
    public required bool CandlesAvailable { get; init; }

    public string? CandlesUnavailableReason { get; init; }

    public required IReadOnlyList<ChartCandleDto> Candles { get; init; }

    public required bool TradeMarkersAvailable { get; init; }

    public string? TradeMarkersUnavailableReason { get; init; }

    public required IReadOnlyList<TradeMarkerDto> TradeMarkers { get; init; }
}
