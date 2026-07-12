using TradingBot.Domain.Backtesting;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Validation;

/// <summary>
/// One sequential, non-overlapping segment of history evaluated by <see cref="WalkForwardEngine"/>.
/// Every fold starts from the same <c>InitialEquity</c> as every other fold — folds are scored
/// independently rather than chaining equity forward, so a bad early fold cannot depress every
/// later fold's own result.
/// </summary>
public sealed record WalkForwardFold(int FoldIndex, Instant StartTimeUtc, Instant EndTimeUtc, BacktestResult Result);
