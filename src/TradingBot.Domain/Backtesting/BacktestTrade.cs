using TradingBot.Domain.Primitives;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Backtesting;

/// <summary>
/// One exit event — a full close or one partial take-profit rung — not a full entry-to-exit
/// round trip. A single position can produce several of these (e.g. a partial take-profit
/// followed later by a stop-loss on the remainder); reconstructing round trips from the sequence
/// is a reporting concern for a caller, not something this type needs to model itself.
/// </summary>
public sealed record BacktestTrade(
    Instant ExitTimeUtc, TradeSide Side, Price ExitPrice, Quantity ExitQuantity, decimal Fee, decimal RealizedPnlDelta, ExitReason Reason);
