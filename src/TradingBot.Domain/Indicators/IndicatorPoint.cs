using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>
/// One timestamped value — the output shape for every single-line indicator (SMA, EMA, RSI, ATR,
/// VWAP) and also the generic "timestamped decimal series" input/output shape the calculators use
/// internally to compose with one another (e.g. MACD's signal line is an EMA computed over the
/// MACD line's own <see cref="IndicatorPoint"/> series, not over raw candles).
/// </summary>
public sealed record IndicatorPoint(Instant Timestamp, decimal Value);
