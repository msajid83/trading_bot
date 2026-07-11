using TradingBot.Domain.Audit;

namespace TradingBot.Persistence.Backup;

/// <summary>Result of verifying a backup file: both SQLite's own structural integrity check and
/// the audit chain's tamper-evidence check must pass.</summary>
public sealed record BackupIntegrityResult(bool IsValid, string? SqliteIntegrityCheckResult, AuditChainVerification? ChainVerification, string? FailureReason)
{
    public static BackupIntegrityResult Valid(string sqliteIntegrityCheckResult, AuditChainVerification chainVerification) =>
        new(true, sqliteIntegrityCheckResult, chainVerification, null);

    public static BackupIntegrityResult Invalid(string failureReason, string? sqliteIntegrityCheckResult = null, AuditChainVerification? chainVerification = null) =>
        new(false, sqliteIntegrityCheckResult, chainVerification, failureReason);
}
