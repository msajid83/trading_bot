using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Account;

/// <summary>The full response of Binance's signed <c>GET /api/v3/account</c> endpoint: verified
/// permissions, every asset balance, and the account's commission rates.</summary>
public sealed record AccountSnapshot
{
    private AccountSnapshot(
        AccountPermissions permissions, IReadOnlyList<AccountBalance> balances,
        decimal makerCommissionRate, decimal takerCommissionRate, Instant updateTimeUtc)
    {
        Permissions = permissions;
        Balances = balances;
        MakerCommissionRate = makerCommissionRate;
        TakerCommissionRate = takerCommissionRate;
        UpdateTimeUtc = updateTimeUtc;
    }

    public AccountPermissions Permissions { get; }

    public IReadOnlyList<AccountBalance> Balances { get; }

    public decimal MakerCommissionRate { get; }

    public decimal TakerCommissionRate { get; }

    public Instant UpdateTimeUtc { get; }

    public static AccountSnapshot Create(
        AccountPermissions permissions, IReadOnlyList<AccountBalance> balances,
        decimal makerCommissionRate, decimal takerCommissionRate, Instant updateTimeUtc)
    {
        Guard.AgainstNull(permissions, nameof(permissions));
        Guard.AgainstNull(balances, nameof(balances));
        Guard.AgainstNegative(makerCommissionRate, nameof(makerCommissionRate));
        Guard.AgainstNegative(takerCommissionRate, nameof(takerCommissionRate));

        return new AccountSnapshot(permissions, balances, makerCommissionRate, takerCommissionRate, updateTimeUtc);
    }
}
