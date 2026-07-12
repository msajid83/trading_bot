using TradingBot.Domain.Indicators;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.PriceAction;

/// <summary>
/// Compares consecutive same-type price swings against an oscillator's value (e.g. RSI, MACD)
/// at those same timestamps. A swing lacking an exact oscillator value at its timestamp (most
/// often because it falls inside the oscillator's own warm-up window) is skipped rather than
/// approximated — consistent with this platform's fail-closed philosophy toward incomplete data.
/// </summary>
public static class DivergenceDetector
{
    public static IReadOnlyList<DivergenceSignal> Detect(IReadOnlyList<SwingPoint> priceSwings, IReadOnlyList<IndicatorPoint> oscillator)
    {
        Guard.AgainstNull(priceSwings, nameof(priceSwings));
        Guard.AgainstNull(oscillator, nameof(oscillator));

        Dictionary<Instant, decimal> oscillatorByTimestamp = oscillator.ToDictionary(p => p.Timestamp, p => p.Value);

        List<DivergenceSignal> result = [];
        DetectForType(priceSwings, oscillatorByTimestamp, SwingPointType.Low, result);
        DetectForType(priceSwings, oscillatorByTimestamp, SwingPointType.High, result);

        return [.. result.OrderBy(s => s.Timestamp.Value)];
    }

    private static void DetectForType(
        IReadOnlyList<SwingPoint> priceSwings, Dictionary<Instant, decimal> oscillatorByTimestamp, SwingPointType type, List<DivergenceSignal> result)
    {
        List<SwingPoint> typed = [.. priceSwings.Where(s => s.Type == type)];

        for (int i = 1; i < typed.Count; i++)
        {
            SwingPoint previous = typed[i - 1];
            SwingPoint current = typed[i];

            if (!oscillatorByTimestamp.TryGetValue(previous.Timestamp, out decimal previousOscillator) ||
                !oscillatorByTimestamp.TryGetValue(current.Timestamp, out decimal currentOscillator))
            {
                continue;
            }

            bool priceHigher = current.Price > previous.Price;
            bool priceLower = current.Price < previous.Price;
            bool oscillatorHigher = currentOscillator > previousOscillator;
            bool oscillatorLower = currentOscillator < previousOscillator;

            DivergenceType? divergenceType = type switch
            {
                SwingPointType.Low when priceLower && oscillatorHigher => DivergenceType.RegularBullish,
                SwingPointType.Low when priceHigher && oscillatorLower => DivergenceType.HiddenBullish,
                SwingPointType.High when priceHigher && oscillatorLower => DivergenceType.RegularBearish,
                SwingPointType.High when priceLower && oscillatorHigher => DivergenceType.HiddenBearish,
                _ => null,
            };

            if (divergenceType is { } value)
            {
                result.Add(new DivergenceSignal(current.Timestamp, value, previous.Price, current.Price, previousOscillator, currentOscillator));
            }
        }
    }
}
