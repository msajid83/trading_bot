using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Charting;

/// <summary>One OHLCV bar for the chart panel — a thin, chart-specific projection of
/// <c>Domain.Candles.Candle</c> rather than reusing it directly, since a chart only ever needs
/// these five values and not the full candle aggregate's own construction/validation surface.</summary>
public sealed record ChartCandle(Instant OpenTimeUtc, decimal Open, decimal High, decimal Low, decimal Close, decimal Volume);
