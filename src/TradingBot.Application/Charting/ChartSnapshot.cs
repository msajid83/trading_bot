namespace TradingBot.Application.Charting;

/// <summary>
/// What <see cref="ChartDataService.GetChartAsync"/> can honestly report for one symbol. Trade
/// markers are deliberately not part of this type — no persisted trade history exists anywhere
/// in this codebase yet (same conclusion stage 31's ADR 0032 reached for the dashboard's
/// exposure/P&amp;L panels), so the Service composes that "always empty, with a reason" part of
/// the wire response directly rather than threading a permanently-empty concept through an
/// Application-level type that would only ever hold one value.
/// </summary>
public sealed record ChartSnapshot(bool CandlesAvailable, string? CandlesUnavailableReason, IReadOnlyList<ChartCandle> Candles);
