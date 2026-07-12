namespace TradingBot.Application.Exchange;

/// <summary>
/// Thrown when the exchange responded with a rate-limit signal (HTTP 429, "too many requests")
/// or an IP ban (HTTP 418) and resilient-retry attempts were exhausted without the request
/// succeeding. Distinct from <see cref="ExchangeRequestException"/> so callers can tell "the
/// exchange is throttling us" — which should back off harder and for longer — apart from a
/// generic transport fault.
/// </summary>
public sealed class ExchangeRateLimitExceededException : ExchangeRequestException
{
    public ExchangeRateLimitExceededException(string message, bool isBanned, TimeSpan? retryAfter)
        : base(message)
    {
        IsBanned = isBanned;
        RetryAfter = retryAfter;
    }

    /// <summary><see langword="true"/> for HTTP 418 (IP auto-banned); <see langword="false"/>
    /// for HTTP 429 (rate limit warning, not yet banned).</summary>
    public bool IsBanned { get; }

    /// <summary>The exchange's own <c>Retry-After</c> value, if it supplied one.</summary>
    public TimeSpan? RetryAfter { get; }
}
