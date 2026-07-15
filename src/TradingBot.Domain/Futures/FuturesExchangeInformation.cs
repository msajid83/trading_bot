using TradingBot.Domain.Exchange;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Futures;

/// <summary>The full response of Binance's USDS-M futures <c>/fapi/v1/exchangeInfo</c> endpoint —
/// the futures analog of <see cref="ExchangeInformation"/>, reusing <see cref="RateLimitRule"/>
/// as-is since the rate-limit-declaration shape is identical between spot and futures.</summary>
public sealed record FuturesExchangeInformation
{
    private FuturesExchangeInformation(
        Instant serverTimeUtc, IReadOnlyList<RateLimitRule> rateLimits, IReadOnlyList<FuturesSymbolInfo> symbols)
    {
        ServerTimeUtc = serverTimeUtc;
        RateLimits = rateLimits;
        Symbols = symbols;
    }

    public Instant ServerTimeUtc { get; }

    public IReadOnlyList<RateLimitRule> RateLimits { get; }

    public IReadOnlyList<FuturesSymbolInfo> Symbols { get; }

    public static FuturesExchangeInformation Create(
        Instant serverTimeUtc, IReadOnlyList<RateLimitRule> rateLimits, IReadOnlyList<FuturesSymbolInfo> symbols)
    {
        Guard.AgainstNull(rateLimits, nameof(rateLimits));
        Guard.AgainstNull(symbols, nameof(symbols));

        return new FuturesExchangeInformation(serverTimeUtc, rateLimits, symbols);
    }
}
