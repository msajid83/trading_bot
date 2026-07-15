using TradingBot.Application.Deployment;

namespace TradingBot.Persistence.Backup;

/// <summary>Implements <see cref="IDatabaseBackupPort"/> over the existing
/// <see cref="SqliteBackupService"/> — takes a fresh timestamped backup and immediately verifies
/// it, since a backup that has never been proven restorable is not yet a trustworthy rollback
/// point.</summary>
public sealed class SqliteBackupDatabasePort(SqliteBackupService backupService, TimeProvider timeProvider) : IDatabaseBackupPort
{
    public async Task<bool> BackupAsync(CancellationToken cancellationToken)
    {
        string backupPath = backupService.GetDefaultBackupPath(timeProvider.GetUtcNow());
        await backupService.BackupAsync(backupPath, cancellationToken).ConfigureAwait(false);

        BackupIntegrityResult integrity = await SqliteBackupService.VerifyBackupIntegrityAsync(backupPath, cancellationToken).ConfigureAwait(false);
        return integrity.IsValid;
    }
}
