using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Account;

/// <summary>Binance's <c>outboundAccountPosition</c> user-data event: the balances that changed,
/// sent whenever an account balance changes (fill, deposit, withdrawal, transfer).</summary>
public sealed record AccountUpdateEvent : UserDataEvent
{
    private AccountUpdateEvent(Instant eventTimeUtc, Instant lastAccountUpdateTimeUtc, IReadOnlyList<AccountBalance> balances)
        : base(eventTimeUtc)
    {
        LastAccountUpdateTimeUtc = lastAccountUpdateTimeUtc;
        Balances = balances;
    }

    public Instant LastAccountUpdateTimeUtc { get; }

    public IReadOnlyList<AccountBalance> Balances { get; }

    public static AccountUpdateEvent Create(Instant eventTimeUtc, Instant lastAccountUpdateTimeUtc, IReadOnlyList<AccountBalance> balances)
    {
        Guard.AgainstNull(balances, nameof(balances));
        return new AccountUpdateEvent(eventTimeUtc, lastAccountUpdateTimeUtc, balances);
    }
}
