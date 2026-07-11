using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Security;

/// <summary>
/// An append-only audit entry for a credential-vault operation. Structurally cannot carry a
/// secret value — there is no field for one — satisfying "no credentials in logs" for this
/// audit trail by construction rather than by convention.
/// </summary>
public sealed record SecretAuditRecord
{
    private SecretAuditRecord(SecretAuditAction action, string key, string changedBySubjectId, Instant occurredAtUtc)
    {
        Action = action;
        Key = key;
        ChangedBySubjectId = changedBySubjectId;
        OccurredAtUtc = occurredAtUtc;
    }

    public SecretAuditAction Action { get; }

    public string Key { get; }

    public string ChangedBySubjectId { get; }

    public Instant OccurredAtUtc { get; }

    public static SecretAuditRecord Create(SecretAuditAction action, string key, string changedBySubjectId, Instant occurredAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(key, nameof(key));
        Guard.AgainstNullOrWhiteSpace(changedBySubjectId, nameof(changedBySubjectId));

        return new SecretAuditRecord(action, key, changedBySubjectId, occurredAtUtc);
    }
}
