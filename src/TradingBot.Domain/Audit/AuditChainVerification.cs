namespace TradingBot.Domain.Audit;

/// <summary>Result of walking an audit chain end to end and checking every entry's hash and
/// link to its predecessor.</summary>
public sealed record AuditChainVerification(bool IsValid, long? FirstInvalidSequenceNumber, string? Reason)
{
    public static AuditChainVerification Valid() => new(true, null, null);

    public static AuditChainVerification Invalid(long firstInvalidSequenceNumber, string reason) =>
        new(false, firstInvalidSequenceNumber, reason);
}
