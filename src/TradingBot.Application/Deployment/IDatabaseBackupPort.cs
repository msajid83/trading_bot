namespace TradingBot.Application.Deployment;

/// <summary>Port over "take a pre-update database backup and prove it's restorable" — kept
/// deliberately narrow (a single boolean outcome) since <c>SafeUpdateOrchestrator</c> only needs
/// to know whether a trustworthy rollback point now exists, not the backup's file path or
/// integrity-check internals. Implemented by <c>Persistence.Backup.SqliteBackupDatabasePort</c>,
/// wrapping <c>Persistence.Backup.SqliteBackupService</c> — kept in <c>TradingBot.Persistence</c>
/// rather than <c>TradingBot.Application</c> because the Application layer may only depend on
/// Domain (see <c>TradingBot.ArchitectureTests</c>).</summary>
public interface IDatabaseBackupPort
{
    /// <summary><see langword="true"/> only when the backup was written AND independently
    /// verified as structurally sound and tamper-evidence-intact.</summary>
    public Task<bool> BackupAsync(CancellationToken cancellationToken);
}
