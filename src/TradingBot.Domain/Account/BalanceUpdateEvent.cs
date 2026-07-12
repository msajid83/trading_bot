using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Account;

/// <summary>Binance's <c>balanceUpdate</c> user-data event: a deposit or withdrawal affecting
/// one asset. <see cref="Delta"/> is signed — negative for a withdrawal, positive for a
/// deposit — unlike every other quantity in this codebase, which is always non-negative by
/// construction.</summary>
public sealed record BalanceUpdateEvent : UserDataEvent
{
    private BalanceUpdateEvent(Instant eventTimeUtc, Asset asset, decimal delta, Instant clearTimeUtc)
        : base(eventTimeUtc)
    {
        Asset = asset;
        Delta = delta;
        ClearTimeUtc = clearTimeUtc;
    }

    public Asset Asset { get; }

    /// <summary>Positive for a deposit, negative for a withdrawal.</summary>
    public decimal Delta { get; }

    public Instant ClearTimeUtc { get; }

    public static BalanceUpdateEvent Create(Instant eventTimeUtc, Asset asset, decimal delta, Instant clearTimeUtc) =>
        new(eventTimeUtc, asset, delta, clearTimeUtc);
}
