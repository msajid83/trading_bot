using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Account;

/// <summary>
/// Base type for every parsed event from Binance's user-data WebSocket stream. Like
/// <c>MarketData.MarketDataEvent</c>, consumers pattern-match on the sealed derived record —
/// <see cref="AccountUpdateEvent"/>, <see cref="OrderUpdateEvent"/>, or
/// <see cref="BalanceUpdateEvent"/> — rather than reading a discriminator field.
/// </summary>
public abstract record UserDataEvent
{
    private protected UserDataEvent(Instant eventTimeUtc)
    {
        EventTimeUtc = eventTimeUtc;
    }

    public Instant EventTimeUtc { get; }
}
