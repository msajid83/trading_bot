using System.Text.RegularExpressions;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.ValueObjects;

/// <summary>
/// A trading pair identifier, e.g. "BTCUSDT". Uppercase alphanumeric only, matching the
/// symbol format used by Binance; normalization happens once here so every consumer works
/// with an already-validated value instead of re-checking exchange formatting rules.
/// </summary>
public readonly partial record struct Symbol
{
    private static readonly Regex Pattern = SymbolPattern();

    private Symbol(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Symbol Create(string value)
    {
        Guard.AgainstNullOrWhiteSpace(value, nameof(value));
        string normalized = value.Trim().ToUpperInvariant();

        if (!Pattern.IsMatch(normalized))
        {
            throw new ArgumentException(
                $"'{value}' is not a valid symbol; expected 2-20 uppercase letters/digits (e.g. BTCUSDT).",
                nameof(value));
        }

        return new Symbol(normalized);
    }

    public override string ToString() => Value;

    [GeneratedRegex("^[A-Z0-9]{2,20}$")]
    private static partial Regex SymbolPattern();
}
