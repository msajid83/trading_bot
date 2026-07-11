using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Security;

/// <summary>
/// Non-secret metadata about a vaulted credential: what it's called, what it's for, and what
/// permissions it's declared to carry. The actual secret bytes live only in the vault
/// (<c>ISecretVault</c>) and are never referenced from this type — a <see cref="SecretDescriptor"/>
/// is safe to log, display, export, or keep in memory indefinitely.
/// </summary>
public sealed record SecretDescriptor
{
    private SecretDescriptor(
        string key,
        string purpose,
        IReadOnlyList<DeclaredApiPermission> declaredPermissions,
        Instant createdAtUtc)
    {
        Key = key;
        Purpose = purpose;
        DeclaredPermissions = declaredPermissions;
        CreatedAtUtc = createdAtUtc;
    }

    /// <summary>The vault key this descriptor describes.</summary>
    public string Key { get; }

    /// <summary>Human-readable purpose, e.g. "Binance Spot API Key (production)".</summary>
    public string Purpose { get; }

    public IReadOnlyList<DeclaredApiPermission> DeclaredPermissions { get; }

    public Instant CreatedAtUtc { get; }

    public static SecretDescriptor Create(
        string key,
        string purpose,
        IReadOnlyList<DeclaredApiPermission> declaredPermissions,
        Instant createdAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(key, nameof(key));
        Guard.AgainstNullOrWhiteSpace(purpose, nameof(purpose));
        Guard.AgainstNull(declaredPermissions, nameof(declaredPermissions));

        if (declaredPermissions.Contains(DeclaredApiPermission.Withdraw))
        {
            throw new WithdrawalPermissionProhibitedException(key);
        }

        return new SecretDescriptor(key, purpose, [.. declaredPermissions.Distinct()], createdAtUtc);
    }
}
