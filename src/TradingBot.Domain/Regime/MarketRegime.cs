namespace TradingBot.Domain.Regime;

/// <summary>The classified state of a symbol's current market behavior. Evaluated in priority
/// order by <see cref="MarketRegimeClassifier"/> — see that type's doc comment for the exact rule
/// order and why <see cref="Abnormal"/> and <see cref="Breakout"/> outrank the others.</summary>
public enum MarketRegime
{
    Trending,
    Ranging,
    Breakout,
    Volatile,
    Uncertain,
    Abnormal,
}
