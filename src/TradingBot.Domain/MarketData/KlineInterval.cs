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

    /// <summary>
    /// Resolves this interval to a fixed <see cref="TimeSpan"/> for candle-bucket arithmetic —
    /// true for every unit except month ("M"), which has no fixed length (28-31 days) and
    /// therefore cannot be bucketed by simple epoch-aligned division the way every other unit
    /// can. Returns <see langword="false"/> for month rather than an approximate duration: a
    /// wrong-but-plausible 30-day bucket would silently misalign monthly candles, which is worse
    /// than the candle engine (<c>Application.MarketData.CandleEngine</c>) explicitly not
    /// supporting month intervals yet.
    /// </summary>
    public bool TryGetFixedDuration(out TimeSpan duration)
    {
        char unit = Value[^1];
        int count = int.Parse(Value[..^1], System.Globalization.CultureInfo.InvariantCulture);

        duration = unit switch
        {
            's' => TimeSpan.FromSeconds(count),
            'm' => TimeSpan.FromMinutes(count),
            'h' => TimeSpan.FromHours(count),
            'd' => TimeSpan.FromDays(count),
            'w' => TimeSpan.FromDays(count * 7),
            _ => TimeSpan.Zero,
        };

        return duration > TimeSpan.Zero;
    }

    [GeneratedRegex("^[0-9]+[smhdwM]$")]
    private static partial Regex IntervalPattern();
}
