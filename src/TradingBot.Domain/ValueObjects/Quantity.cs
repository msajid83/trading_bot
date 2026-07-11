using System.Globalization;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.ValueObjects;

/// <summary>
/// A strictly-positive order/position size expressed as <see cref="decimal"/>. Zero-size
/// quantities are meaningless (there is no such thing as an order for zero units) and are
/// rejected at construction.
/// </summary>
public readonly record struct Quantity
{
    private Quantity(decimal value)
    {
        Value = value;
    }

    public decimal Value { get; }

    public static Quantity Create(decimal value)
    {
        Guard.AgainstNegativeOrZero(value, nameof(value));
        return new Quantity(value);
    }

    public static Quantity operator +(Quantity left, Quantity right) => Create(left.Value + right.Value);

    public static bool operator <(Quantity left, Quantity right) => left.Value < right.Value;

    public static bool operator >(Quantity left, Quantity right) => left.Value > right.Value;

    public static bool operator <=(Quantity left, Quantity right) => left.Value <= right.Value;

    public static bool operator >=(Quantity left, Quantity right) => left.Value >= right.Value;

    public override string ToString() => Value.ToString("0.####################", CultureInfo.InvariantCulture);
}
