using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.PriceAction;

/// <summary>
/// One breakout of a price level, classified as confirmed (price stayed through the level for the
/// full confirmation window) or a false breakout (price closed back on the original side within
/// that window). <see cref="ReversalOrLastConfirmationTimestamp"/> is the reversing candle's
/// timestamp for a false breakout, or the last-checked candle's timestamp for a confirmed one.
/// </summary>
public sealed record BreakoutSignal(
    Instant Timestamp, decimal Level, decimal BreakoutClosePrice, BreakoutDirection Direction, bool IsConfirmed,
    Instant ReversalOrLastConfirmationTimestamp);
