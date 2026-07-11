using System.Threading;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;

namespace TradingBot.Application.Security;

/// <summary>
/// Orchestrates <see cref="ISecretVault"/> (raw encrypted bytes) with
/// <see cref="SecretDescriptor"/> (non-secret metadata) and an append-only
/// <see cref="SecretAuditRecord"/> history. Callers are expected to have already authorized the
/// action via <see cref="AuthorizationService"/> (<c>Permission.ManageApiCredentials</c>,
/// a dangerous action) — this service performs the vault mechanics and the structural
/// "no withdrawal permission" check, not the authorization check itself, keeping the two
/// concerns separate.
/// </summary>
public sealed class CredentialVaultService(ISecretVault vault)
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, SecretDescriptor> _descriptors = [];
    private readonly List<SecretAuditRecord> _history = [];

    public async Task StoreCredentialAsync(
        UserIdentity actor,
        string key,
        string purpose,
        IReadOnlyList<DeclaredApiPermission> declaredPermissions,
        ReadOnlyMemory<byte> secretValue,
        Instant occurredAtUtc,
        CancellationToken cancellationToken)
    {
        // Throws WithdrawalPermissionProhibitedException before anything is written if the
        // caller declared Withdraw — validate first, touch the vault second.
        SecretDescriptor descriptor = SecretDescriptor.Create(key, purpose, declaredPermissions, occurredAtUtc);

        await vault.StoreAsync(key, secretValue, cancellationToken).ConfigureAwait(false);

        SecretAuditRecord record = SecretAuditRecord.Create(SecretAuditAction.Stored, key, actor.SubjectId, occurredAtUtc);

        lock (_lock)
        {
            _descriptors[key] = descriptor;
            _history.Add(record);
        }
    }

    public async Task DeleteCredentialAsync(UserIdentity actor, string key, Instant occurredAtUtc, CancellationToken cancellationToken)
    {
        await vault.DeleteAsync(key, cancellationToken).ConfigureAwait(false);

        SecretAuditRecord record = SecretAuditRecord.Create(SecretAuditAction.Deleted, key, actor.SubjectId, occurredAtUtc);

        lock (_lock)
        {
            _descriptors.Remove(key);
            _history.Add(record);
        }
    }

    public Task<ReadOnlyMemory<byte>?> RetrieveCredentialAsync(string key, CancellationToken cancellationToken) =>
        vault.RetrieveAsync(key, cancellationToken);

    public IReadOnlyList<SecretDescriptor> Descriptors
    {
        get
        {
            lock (_lock)
            {
                return [.. _descriptors.Values];
            }
        }
    }

    public IReadOnlyList<SecretAuditRecord> History
    {
        get
        {
            lock (_lock)
            {
                return _history.ToArray();
            }
        }
    }
}
