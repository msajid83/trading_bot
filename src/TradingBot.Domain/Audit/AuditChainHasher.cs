using System.Security.Cryptography;
using System.Text;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Audit;

/// <summary>
/// Computes the SHA-256 hash that links one <see cref="AuditEntry"/> to the next, giving the
/// append-only audit log tamper evidence: changing or deleting any historical entry breaks the
/// hash of every entry after it, which <see cref="AuditEntry.VerifyLinksTo"/> and a full-chain
/// walk can detect. Pure and deterministic — no I/O, no clock, safe to unit test directly.
/// </summary>
public static class AuditChainHasher
{
    public static string ComputeHash(long sequenceNumber, string entryType, string payload, Instant occurredAtUtc, string? previousEntryHash)
    {
        // Each field is prefixed with its own UTF-8 byte length before being appended, not
        // separated by a delimiter character. A newline (or any other fixed delimiter) inside
        // EntryType or Payload would otherwise let two different (EntryType, Payload) pairs
        // concatenate into the identical byte sequence — e.g. EntryType="a\nb", Payload="c" and
        // EntryType="a", Payload="b\nc" both joined with '\n' produce "a\nb\nc" either way. A
        // length prefix makes that ambiguity impossible: the parser (conceptually) always knows
        // exactly where one field ends and the next begins, regardless of the field's content.
        var builder = new StringBuilder();
        AppendField(builder, sequenceNumber.ToString(System.Globalization.CultureInfo.InvariantCulture));
        AppendField(builder, entryType);
        AppendField(builder, payload);
        AppendField(builder, occurredAtUtc.Value.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
        AppendField(builder, previousEntryHash ?? string.Empty);

        byte[] bytes = Encoding.UTF8.GetBytes(builder.ToString());
        byte[] hash = SHA256.HashData(bytes);
        return Convert.ToHexStringLower(hash);
    }

    private static void AppendField(StringBuilder builder, string value)
    {
        int byteLength = Encoding.UTF8.GetByteCount(value);
        builder.Append(byteLength).Append(':').Append(value);
    }

    /// <summary>
    /// Walks a chain of entries, already ordered by <see cref="AuditEntry.SequenceNumber"/>,
    /// checking every entry's own hash and its link to its predecessor. Shared by
    /// <c>TradingBot.Persistence.Audit.AuditLogRepository</c> (verifying the live database) and
    /// <c>TradingBot.Persistence.Backup.SqliteBackupService</c> (verifying a restored backup) so
    /// the verification logic exists in exactly one place.
    /// </summary>
    public static AuditChainVerification VerifyChain(IReadOnlyList<AuditEntry> orderedEntries)
    {
        AuditEntry? previous = null;

        foreach (AuditEntry entry in orderedEntries)
        {
            if (!entry.VerifyIntegrity())
            {
                return AuditChainVerification.Invalid(entry.SequenceNumber, "Stored hash does not match recomputed hash.");
            }

            if (!entry.VerifyLinksTo(previous))
            {
                return AuditChainVerification.Invalid(entry.SequenceNumber, "Entry does not correctly link to its predecessor.");
            }

            previous = entry;
        }

        return AuditChainVerification.Valid();
    }
}
