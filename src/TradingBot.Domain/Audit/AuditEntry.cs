using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Audit;

/// <summary>
/// One entry in the system-wide, append-only, tamper-evident audit log. Any audit-worthy event
/// — a state machine transition, a configuration change, a credential operation — is recorded
/// here as a typed, freeform payload rather than each subsystem inventing its own storage; the
/// hash chain (<see cref="AuditChainHasher"/>) is what makes this durable persistence
/// "tamper-evident" rather than just "a log table". Storage/repository concerns
/// (<c>TradingBot.Persistence</c>) are entirely separate from this pure domain record.
/// </summary>
public sealed record AuditEntry
{
    private AuditEntry(
        long sequenceNumber,
        string entryType,
        string payload,
        Instant occurredAtUtc,
        string? previousEntryHash,
        string entryHash)
    {
        SequenceNumber = sequenceNumber;
        EntryType = entryType;
        Payload = payload;
        OccurredAtUtc = occurredAtUtc;
        PreviousEntryHash = previousEntryHash;
        EntryHash = entryHash;
    }

    /// <summary>1-based, strictly increasing, gap-free position in the chain.</summary>
    public long SequenceNumber { get; }

    /// <summary>A short category discriminator, e.g. "BotStateTransition" or "ConfigurationChange".
    /// Freeform by design — new producers do not require a schema change.</summary>
    public string EntryType { get; }

    /// <summary>Freeform payload (typically JSON) describing the event. This type does not
    /// interpret it.</summary>
    public string Payload { get; }

    public Instant OccurredAtUtc { get; }

    /// <summary><see langword="null"/> only for the first entry in the chain.</summary>
    public string? PreviousEntryHash { get; }

    public string EntryHash { get; }

    /// <summary>Creates the first entry in a new chain (sequence 1, no previous hash).</summary>
    public static AuditEntry CreateFirst(string entryType, string payload, Instant occurredAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(entryType, nameof(entryType));
        Guard.AgainstNull(payload, nameof(payload));

        const long firstSequenceNumber = 1;
        string hash = AuditChainHasher.ComputeHash(firstSequenceNumber, entryType, payload, occurredAtUtc, previousEntryHash: null);

        return new AuditEntry(firstSequenceNumber, entryType, payload, occurredAtUtc, previousEntryHash: null, hash);
    }

    /// <summary>Creates the next entry, linked to <paramref name="previous"/> via its hash.</summary>
    public static AuditEntry CreateNext(AuditEntry previous, string entryType, string payload, Instant occurredAtUtc)
    {
        Guard.AgainstNull(previous, nameof(previous));
        Guard.AgainstNullOrWhiteSpace(entryType, nameof(entryType));
        Guard.AgainstNull(payload, nameof(payload));

        long nextSequenceNumber = previous.SequenceNumber + 1;
        string hash = AuditChainHasher.ComputeHash(nextSequenceNumber, entryType, payload, occurredAtUtc, previous.EntryHash);

        return new AuditEntry(nextSequenceNumber, entryType, payload, occurredAtUtc, previous.EntryHash, hash);
    }

    /// <summary>Reconstructs an entry from already-persisted, already-hashed data (used when
    /// loading from storage) without recomputing the hash — <see cref="VerifyIntegrity"/> is the
    /// separate, explicit step that recomputes and compares it.</summary>
    public static AuditEntry Reconstitute(
        long sequenceNumber,
        string entryType,
        string payload,
        Instant occurredAtUtc,
        string? previousEntryHash,
        string entryHash)
    {
        Guard.AgainstNullOrWhiteSpace(entryType, nameof(entryType));
        Guard.AgainstNull(payload, nameof(payload));
        Guard.AgainstNullOrWhiteSpace(entryHash, nameof(entryHash));

        return new AuditEntry(sequenceNumber, entryType, payload, occurredAtUtc, previousEntryHash, entryHash);
    }

    /// <summary>Recomputes this entry's hash from its own fields and compares it to
    /// <see cref="EntryHash"/> — detects a row tampered with directly in storage.</summary>
    public bool VerifyIntegrity()
    {
        string recomputed = AuditChainHasher.ComputeHash(SequenceNumber, EntryType, Payload, OccurredAtUtc, PreviousEntryHash);
        return string.Equals(recomputed, EntryHash, StringComparison.Ordinal);
    }

    /// <summary>Whether this entry is correctly linked immediately after <paramref name="previous"/>
    /// in the chain (sequence numbers consecutive, hash matches).</summary>
    public bool VerifyLinksTo(AuditEntry? previous)
    {
        if (previous is null)
        {
            return SequenceNumber == 1 && PreviousEntryHash is null;
        }

        return SequenceNumber == previous.SequenceNumber + 1 &&
               string.Equals(PreviousEntryHash, previous.EntryHash, StringComparison.Ordinal);
    }
}
