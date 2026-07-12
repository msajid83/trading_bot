using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Exchange;

/// <summary>
/// One declared rate limit from <c>exchangeInfo</c>'s <c>rateLimits</c> array, e.g. "1200 request
/// weight per 1 minute". <see cref="RateLimitType"/> and <see cref="Interval"/> are validated
/// strings rather than closed enums for the same reason as <see cref="SymbolTradingStatus"/>: the
/// exchange can introduce new values without this codebase needing to recognize them by name to
/// still report them faithfully.
/// </summary>
public sealed record RateLimitRule
{
    private RateLimitRule(string rateLimitType, string interval, int intervalNum, int limit)
    {
        RateLimitType = rateLimitType;
        Interval = interval;
        IntervalNum = intervalNum;
        Limit = limit;
    }

    public string RateLimitType { get; }

    public string Interval { get; }

    public int IntervalNum { get; }

    public int Limit { get; }

    public static RateLimitRule Create(string rateLimitType, string interval, int intervalNum, int limit)
    {
        Guard.AgainstNullOrWhiteSpace(rateLimitType, nameof(rateLimitType));
        Guard.AgainstNullOrWhiteSpace(interval, nameof(interval));

        if (intervalNum <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(intervalNum), intervalNum, "Value must be strictly positive.");
        }

        if (limit <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), limit, "Value must be strictly positive.");
        }

        return new RateLimitRule(rateLimitType.Trim().ToUpperInvariant(), interval.Trim().ToUpperInvariant(), intervalNum, limit);
    }
}
