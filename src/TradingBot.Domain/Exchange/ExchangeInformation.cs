using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Exchange;

/// <summary>The full response of Binance's <c>exchangeInfo</c> endpoint: every tradable symbol's
/// metadata plus the exchange's declared rate limits. Large and slow-changing — callers should
/// cache this, not fetch it on every request (unlike <see cref="ExchangeTimeSample"/>, which is
/// cheap and meant to be sampled repeatedly).</summary>
public sealed record ExchangeInformation
{
    private ExchangeInformation(
        string timezone, Instant serverTimeUtc, IReadOnlyList<RateLimitRule> rateLimits, IReadOnlyList<ExchangeSymbolInfo> symbols)
    {
        Timezone = timezone;
        ServerTimeUtc = serverTimeUtc;
        RateLimits = rateLimits;
        Symbols = symbols;
    }

    public string Timezone { get; }

    public Instant ServerTimeUtc { get; }

    public IReadOnlyList<RateLimitRule> RateLimits { get; }

    public IReadOnlyList<ExchangeSymbolInfo> Symbols { get; }

    public static ExchangeInformation Create(
        string timezone, Instant serverTimeUtc, IReadOnlyList<RateLimitRule> rateLimits, IReadOnlyList<ExchangeSymbolInfo> symbols)
    {
        Guard.AgainstNullOrWhiteSpace(timezone, nameof(timezone));
        Guard.AgainstNull(rateLimits, nameof(rateLimits));
        Guard.AgainstNull(symbols, nameof(symbols));

        return new ExchangeInformation(timezone, serverTimeUtc, rateLimits, symbols);
    }
}
