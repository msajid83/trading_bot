using System.Globalization;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.ValueObjects;

/// <summary>
/// A strictly-positive price expressed as <see cref="decimal"/> per the coding standard's
/// "use decimal for financial values" rule. Zero and negative prices are structurally invalid
/// and rejected at construction rather than left for a downstream check to catch.
/// </summary>
public readonly record struct Price
{
    private Price(decimal value)
    {
        Value = value;
    }

    public decimal Value { get; }

    public static Price Create(decimal value)
    {
        Guard.AgainstNegativeOrZero(value, nameof(value));
        return new Price(value);
    }

    public static Price operator *(Price price, decimal factor) => Create(price.Value * factor);

    public override string ToString() => Value.ToString("0.####################", CultureInfo.InvariantCulture);
}
