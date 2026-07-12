namespace TradingBot.Domain.PriceAction;

/// <summary>
/// Regular divergence signals a potential reversal (price and oscillator disagree on direction at
/// swing extremes); hidden divergence signals a potential trend continuation (a shallower pullback
/// on the oscillator than on price, or vice versa).
/// </summary>
public enum DivergenceType
{
    RegularBullish,
    RegularBearish,
    HiddenBullish,
    HiddenBearish,
}
