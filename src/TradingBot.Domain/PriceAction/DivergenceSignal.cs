using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.PriceAction;

/// <summary>One divergence between two consecutive same-type swing points and an oscillator's
/// value at those same two timestamps.</summary>
public sealed record DivergenceSignal(
    Instant Timestamp,
    DivergenceType Type,
    decimal FirstSwingPrice,
    decimal SecondSwingPrice,
    decimal FirstOscillatorValue,
    decimal SecondOscillatorValue);
