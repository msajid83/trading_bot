using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Backtesting;

/// <summary>One mark-to-market equity observation, taken once per processed candle: realized cash
/// plus the unrealized PnL of whatever position (if any) is open at that bar's close.</summary>
public sealed record EquityCurvePoint(Instant TimestampUtc, decimal Equity);
