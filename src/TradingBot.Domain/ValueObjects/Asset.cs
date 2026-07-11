using System.Text.RegularExpressions;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.ValueObjects;

/// <summary>
/// A single asset ticker, e.g. "USDT" or "BTC" — distinct from <see cref="Symbol"/>, which is
/// a trading *pair* (e.g. "BTCUSDT"). Used for balances, commissions, and PnL currency.
/// </summary>
public readonly partial record struct Asset
{
    private static readonly Regex Pattern = AssetPattern();

    private Asset(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Asset Create(string value)
    {
        Guard.AgainstNullOrWhiteSpace(value, nameof(value));
        string normalized = value.Trim().ToUpperInvariant();

        if (!Pattern.IsMatch(normalized))
        {
            throw new ArgumentException(
                $"'{value}' is not a valid asset ticker; expected 1-20 uppercase letters/digits (e.g. USDT).",
                nameof(value));
        }

        return new Asset(normalized);
    }

    public override string ToString() => Value;

    [GeneratedRegex("^[A-Z0-9]{1,20}$")]
    private static partial Regex AssetPattern();
}
