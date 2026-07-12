using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>One MACD (Moving Average Convergence/Divergence) reading: the MACD line itself (fast
/// EMA minus slow EMA), its signal line (an EMA of the MACD line), and the histogram (their
/// difference).</summary>
public sealed record MacdPoint(Instant Timestamp, decimal Macd, decimal Signal, decimal Histogram);
