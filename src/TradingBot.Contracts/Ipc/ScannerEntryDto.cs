namespace TradingBot.Contracts.Ipc;

/// <summary>
/// One symbol's live market snapshot from the configured watchlist — real price/volume/freshness
/// data fetched on demand from recent historical candles, not a fabricated placeholder. Serves
/// both the scanner panel (<see cref="LastPrice"/>/<see cref="PriceChangePercent"/>/
/// <see cref="VolumeSum"/>) and the data-quality panel (<see cref="LastCandleAgeSeconds"/>/
/// <see cref="IsStale"/>) from the same fetch — two dashboard views over one real data source
/// rather than two separate live queries for what is fundamentally the same underlying fact.
/// </summary>
public sealed record ScannerEntryDto
{
    public required string Symbol { get; init; }

    public required decimal LastPrice { get; init; }

    /// <summary>Percent change from the oldest to the newest candle in the fetched window.</summary>
    public required decimal PriceChangePercent { get; init; }

    public required decimal VolumeSum { get; init; }

    public required double LastCandleAgeSeconds { get; init; }

    public required bool IsStale { get; init; }
}
