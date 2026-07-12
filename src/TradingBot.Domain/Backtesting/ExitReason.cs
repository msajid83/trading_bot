namespace TradingBot.Domain.Backtesting;

/// <summary>Why one <see cref="BacktestTrade"/> exit happened. Mirrors
/// <c>PositionManagement.ExitActionKind</c> plus one case that engine has no concept of:
/// the backtest simply running out of candles with a position still open.</summary>
public enum ExitReason
{
    StopLoss,
    TrailingStop,
    BreakEven,
    TakeProfit,
    TimeStop,

    /// <summary>The historical candle series ended while a position was still open; it was
    /// force-closed at the final candle's close price for reporting purposes.</summary>
    EndOfBacktest,
}
