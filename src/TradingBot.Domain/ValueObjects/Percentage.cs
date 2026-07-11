using System.Globalization;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.ValueObjects;

/// <summary>
/// A fraction in the inclusive range [0, 1] — e.g. signal confidence, risk-per-trade limits.
/// Bounded at construction so an out-of-range value (a bug, not user input) fails immediately
/// instead of silently propagating into a risk calculation.
/// </summary>
public readonly record struct Percentage
{
    private Percentage(decimal value)
    {
        Value = value;
    }

    /// <summary>The fraction, e.g. 0.25m for 25%.</summary>
    public decimal Value { get; }

    public static Percentage Create(decimal value)
    {
        Guard.AgainstOutOfRange(value, 0m, 1m, nameof(value));
        return new Percentage(value);
    }

    public static Percentage FromPercent(decimal percent) => Create(percent / 100m);

    public override string ToString() => (Value * 100m).ToString("0.####", CultureInfo.InvariantCulture) + "%";
}
