namespace TradingBot.Contracts.Ipc;

/// <summary>One OHLCV bar for the chart panel.</summary>
public sealed record ChartCandleDto
{
    public required DateTimeOffset OpenTimeUtc { get; init; }

    public required decimal Open { get; init; }

    public required decimal High { get; init; }

    public required decimal Low { get; init; }

    public required decimal Close { get; init; }

    public required decimal Volume { get; init; }
}
