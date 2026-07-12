namespace TradingBot.Domain.Signals;

/// <summary>
/// Maps an arbitrary raw indicator/pattern/microstructure value into the common [-1, 1]
/// <see cref="SignalReading.Score"/> range every signal source must produce.
/// </summary>
public static class SignalNormalization
{
    /// <summary>For a value with known bounds (e.g. RSI's 0-100 range): linearly maps
    /// <paramref name="min"/>..<paramref name="max"/> to -1..1, centered at the midpoint, and
    /// clamps if <paramref name="value"/> falls outside the given bounds.</summary>
    public static decimal NormalizeFromRange(decimal value, decimal min, decimal max)
    {
        if (max <= min)
        {
            throw new ArgumentException("max must be greater than min.", nameof(max));
        }

        decimal midpoint = (min + max) / 2m;
        decimal halfRange = (max - min) / 2m;

        return Math.Clamp((value - midpoint) / halfRange, -1m, 1m);
    }

    /// <summary>For an unbounded signed value (e.g. a MACD histogram): linearly scales by
    /// <paramref name="saturationPoint"/> — the magnitude beyond which the reading is treated as
    /// maximally strong — and clamps to -1..1.</summary>
    public static decimal NormalizeSigned(decimal value, decimal saturationPoint)
    {
        if (saturationPoint <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(saturationPoint), saturationPoint, "Value must be strictly positive.");
        }

        return Math.Clamp(value / saturationPoint, -1m, 1m);
    }
}
