using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.LiveGating;

/// <summary>
/// Configurable thresholds a sustained observation period (paper trading, or a Testnet soak) must
/// clear before <see cref="SoakEvaluator"/> will pass it — the same "every criterion is optional,
/// permissive unless explicitly configured" convention <c>Validation.PromotionCriteria</c> already
/// established, applied to elapsed wall-clock time and realized trade history instead of
/// walk-forward fold statistics.
/// </summary>
public sealed record SoakCriteria
{
    private SoakCriteria(TimeSpan? minDuration, int? minTradeCount, Percentage? maxDrawdown)
    {
        MinDuration = minDuration;
        MinTradeCount = minTradeCount;
        MaxDrawdown = maxDrawdown;
    }

    /// <summary>Minimum wall-clock time the soak must have been running, e.g. 7 days.</summary>
    public TimeSpan? MinDuration { get; }

    public int? MinTradeCount { get; }

    public Percentage? MaxDrawdown { get; }

    public static SoakCriteria Create(TimeSpan? minDuration = null, int? minTradeCount = null, Percentage? maxDrawdown = null)
    {
        if (minDuration is { } duration && duration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(minDuration), duration, "Value must be strictly positive.");
        }

        if (minTradeCount is { } count)
        {
            Guard.AgainstNegativeOrZero(count, nameof(minTradeCount));
        }

        return new SoakCriteria(minDuration, minTradeCount, maxDrawdown);
    }
}
