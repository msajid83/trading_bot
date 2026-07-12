namespace TradingBot.Domain.Signals;

/// <summary>Broad grouping for a registered signal source — used for default weighting and for
/// presenting a composite score's contributors by theme.</summary>
public enum SignalCategory
{
    Trend,
    Momentum,
    Volatility,
    Volume,
    Structure,
    Microstructure,
}
