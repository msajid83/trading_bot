using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Account;

/// <summary>One asset's free/locked balance, as reported by Binance's account endpoint.</summary>
public sealed record AccountBalance
{
    private AccountBalance(Asset asset, decimal free, decimal locked)
    {
        Asset = asset;
        Free = free;
        Locked = locked;
    }

    public Asset Asset { get; }

    public decimal Free { get; }

    public decimal Locked { get; }

    public decimal Total => Free + Locked;

    public static AccountBalance Create(Asset asset, decimal free, decimal locked)
    {
        Guard.AgainstNegative(free, nameof(free));
        Guard.AgainstNegative(locked, nameof(locked));

        return new AccountBalance(asset, free, locked);
    }
}
