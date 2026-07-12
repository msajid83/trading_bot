using System.Text.RegularExpressions;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.MarketData;

/// <summary>A candlestick interval, e.g. "1m", "1h", "1d". Validated by shape (a count followed
/// by a unit letter) rather than an exact enumerated list — Binance has added new intervals over
/// time (e.g. "1s"), and a closed list would reject a legitimate new one exchange-reported kline
/// events use before this codebase is updated to know its name specifically.</summary>
public readonly partial record struct KlineInterval
{
    private static readonly Regex Pattern = IntervalPattern();

    public static readonly KlineInterval OneMinute = new("1m");

    private KlineInterval(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static KlineInterval Create(string value)
    {
        Guard.AgainstNullOrWhiteSpace(value, nameof(value));
        string trimmed = value.Trim();

        if (!Pattern.IsMatch(trimmed))
        {
            throw new ArgumentException(
                $"'{value}' is not a recognized kline interval shape (e.g. 1m, 5m, 1h, 1d).", nameof(value));
        }

        return new KlineInterval(trimmed);
    }

    public override string ToString() => Value;

    [GeneratedRegex("^[0-9]+[smhdwM]$")]
    private static partial Regex IntervalPattern();
}
