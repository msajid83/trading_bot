using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Dashboard;

/// <summary>One symbol's real, on-demand market snapshot — serves both the scanner and
/// data-quality dashboard panels; see <see cref="DashboardSnapshot"/>'s own doc comment.</summary>
public sealed record ScannerSnapshotEntry(
    Symbol Symbol, decimal LastPrice, decimal PriceChangePercent, decimal VolumeSum, TimeSpan LastCandleAge, bool IsStale);
