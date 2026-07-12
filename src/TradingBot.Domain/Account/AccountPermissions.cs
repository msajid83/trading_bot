using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Account;

/// <summary>
/// The API key's *actual*, exchange-verified permissions — as opposed to
/// <c>TradingBot.Domain.Security.SecretDescriptor.DeclaredPermissions</c>, which is only what the
/// operator asserted at storage time. <see cref="CanWithdraw"/> is the single most important
/// field this stage introduces: it is the first point where the platform can verify, against the
/// real exchange, that the non-negotiable "Binance withdrawal permission is prohibited" rule
/// actually holds — not just that nobody declared it locally.
/// </summary>
public sealed record AccountPermissions
{
    private AccountPermissions(bool canTrade, bool canWithdraw, bool canDeposit, IReadOnlyList<string> permissions)
    {
        CanTrade = canTrade;
        CanWithdraw = canWithdraw;
        CanDeposit = canDeposit;
        Permissions = permissions;
    }

    public bool CanTrade { get; }

    /// <summary>Must be <see langword="false"/> for any key this platform is allowed to use —
    /// verified continuously by <c>TradingBot.Infrastructure.Binance.AccountPermissionReadinessCheck</c>.</summary>
    public bool CanWithdraw { get; }

    public bool CanDeposit { get; }

    /// <summary>Binance's account-level permission tags (e.g. "SPOT", "MARGIN"). Open vocabulary,
    /// like <c>Exchange.RateLimitRule</c>'s type/interval — the exchange can report a tag this
    /// codebase doesn't specifically recognize.</summary>
    public IReadOnlyList<string> Permissions { get; }

    public static AccountPermissions Create(bool canTrade, bool canWithdraw, bool canDeposit, IReadOnlyList<string> permissions)
    {
        Guard.AgainstNull(permissions, nameof(permissions));
        return new AccountPermissions(canTrade, canWithdraw, canDeposit, permissions);
    }
}
