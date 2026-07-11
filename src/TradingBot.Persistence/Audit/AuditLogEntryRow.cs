namespace TradingBot.Persistence.Audit;

/// <summary>
/// EF Core row shape for <c>TradingBot.Domain.Audit.AuditEntry</c>. Kept as a plain mapping
/// type separate from the Domain record — the Domain type stays free of persistence framework
/// attributes, same convention as the Configuration import/export DTOs (ADR 0004) and the
/// DPAPI vault's serialization DTO (ADR 0005).
/// </summary>
public sealed class AuditLogEntryRow
{
    public long SequenceNumber { get; set; }

    public string EntryType { get; set; } = string.Empty;

    public string Payload { get; set; } = string.Empty;

    public DateTimeOffset OccurredAtUtc { get; set; }

    public string? PreviousEntryHash { get; set; }

    public string EntryHash { get; set; } = string.Empty;
}
