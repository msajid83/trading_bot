namespace TradingBot.Domain.Sizing;

/// <summary>
/// The four sizing methods stage 23's objective names. <see cref="PositionSizingEngine"/> uses
/// exactly one per evaluation (selected by the caller via <see cref="PositionSizingParameters"/>)
/// to compute a starting quantity, then applies the same universal exposure/ceiling/exchange-
/// filter pipeline to every method's result — the method only decides the starting point, not
/// whether the final size is safe.
/// </summary>
public enum PositionSizingMethod
{
    /// <summary>A constant, pre-configured quantity, independent of equity or price.</summary>
    Fixed,

    /// <summary>Notional equal to a fixed percentage of account equity, converted to quantity at
    /// the intent's reference price.</summary>
    EquityPercent,

    /// <summary>Classic fixed-fractional risk sizing: quantity such that a stop-loss hit loses
    /// exactly <c>Configuration.TradingPolicy.RiskPerTradePercent</c> of equity.</summary>
    FixedFractional,

    /// <summary>Risk-parity sizing using a supplied ATR value in place of the stop distance —
    /// for setups where the stop is itself volatility-derived.</summary>
    Volatility,
}
