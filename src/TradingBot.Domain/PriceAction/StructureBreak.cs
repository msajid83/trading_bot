using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.PriceAction;

/// <summary>A candle's close breaking beyond the most recently confirmed opposing swing level —
/// a bullish break of structure closes above the last confirmed swing high, a bearish one closes
/// below the last confirmed swing low.</summary>
public sealed record StructureBreak(Instant Timestamp, decimal BreakClosePrice, decimal BrokenLevelPrice, BreakOfStructureDirection Direction);
