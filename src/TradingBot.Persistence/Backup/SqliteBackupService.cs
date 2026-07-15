using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TradingBot.Domain.Audit;
using TradingBot.Persistence.Audit;
using TradingBot.Persistence.Options;

namespace TradingBot.Persistence.Backup;

/// <summary>
/// Produces and verifies backups of the SQLite database. A backup is only useful if it is
/// provably restorable, so this type couples "take a backup" with "prove the backup is intact"
/// — <see cref="VerifyBackupIntegrityAsync"/> is not optional tooling bolted on afterward, it is
/// the other half of what "backup and restore verification" means.
/// </summary>
public sealed class SqliteBackupService(IDbContextFactory<TradingBotDbContext> contextFactory, PersistenceOptions options)
{
    /// <summary>A timestamped path alongside the live database file, e.g.
    /// <c>tradingbot.db</c> → <c>tradingbot.20260101T120000Z.bak.db</c>.</summary>
    public string GetDefaultBackupPath(DateTimeOffset atUtc)
    {
        string directory = Path.GetDirectoryName(options.DatabasePath) ?? ".";
        string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(options.DatabasePath);
        string timestamp = atUtc.ToString("yyyyMMddTHHmmssZ", System.Globalization.CultureInfo.InvariantCulture);

        return Path.Combine(directory, "backups", $"{fileNameWithoutExtension}.{timestamp}.bak.db");
    }

    /// <summary>
    /// Writes a consistent, point-in-time snapshot of the live database to
    /// <paramref name="destinationPath"/> using SQLite's <c>VACUUM INTO</c>, which — unlike a
    /// raw file copy — is safe to run while the database is open and produces a compacted,
    /// internally consistent file even if a write is in progress elsewhere.
    /// </summary>
    public async Task BackupAsync(string destinationPath, CancellationToken cancellationToken)
    {
        string? directory = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        if (File.Exists(destinationPath))
        {
            // VACUUM INTO refuses to overwrite an existing file; a backup destination is always
            // a fresh snapshot, never an in-place update.
            File.Delete(destinationPath);
        }

        await using TradingBotDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var connection = (SqliteConnection)context.Database.GetDbConnection();

        bool wasClosed = connection.State != System.Data.ConnectionState.Open;

        if (wasClosed)
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        }

        try
        {
            await using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "VACUUM INTO $destination;";
            command.Parameters.AddWithValue("$destination", destinationPath);
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (wasClosed)
            {
                await connection.CloseAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Opens <paramref name="backupPath"/> independently of the live database and checks both
    /// that SQLite considers the file structurally sound (<c>PRAGMA integrity_check</c>) and
    /// that the audit chain within it is unbroken. A backup that merely "opens without error"
    /// is not the same guarantee as one whose contents have actually been verified.
    /// </summary>
    public static async Task<BackupIntegrityResult> VerifyBackupIntegrityAsync(string backupPath, CancellationToken cancellationToken)
    {
        if (!File.Exists(backupPath))
        {
            return BackupIntegrityResult.Invalid($"Backup file '{backupPath}' does not exist.");
        }

        await using var connection = new SqliteConnection($"Data Source={backupPath}");
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        string integrityCheckResult;

        try
        {
            await using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "PRAGMA integrity_check;";
            integrityCheckResult = (string?)await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false)
                ?? "no result";
        }
        catch (SqliteException ex)
        {
            // A file that isn't a SQLite database at all (e.g. truncated, corrupted, or garbage
            // bytes) fails to even prepare the PRAGMA statement — SQLite raises this as an
            // exception rather than returning a non-"ok" result string.
            return BackupIntegrityResult.Invalid($"File is not a valid SQLite database: {ex.Message}");
        }

        if (!string.Equals(integrityCheckResult, "ok", StringComparison.Ordinal))
        {
            return BackupIntegrityResult.Invalid(
                $"SQLite integrity check failed: {integrityCheckResult}", integrityCheckResult);
        }

        DbContextOptions<TradingBotDbContext> backupContextOptions = new DbContextOptionsBuilder<TradingBotDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var backupContext = new TradingBotDbContext(backupContextOptions);

        List<AuditLogEntryRow> rows = await backupContext.AuditLogEntries
            .AsNoTracking()
            .OrderBy(e => e.SequenceNumber)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<AuditEntry> entries = [.. rows.Select(row => AuditEntry.Reconstitute(
            row.SequenceNumber,
            row.EntryType,
            row.Payload,
            Domain.Primitives.Instant.FromUtc(row.OccurredAtUtc),
            row.PreviousEntryHash,
            row.EntryHash))];

        AuditChainVerification chainVerification = AuditChainHasher.VerifyChain(entries);

        return chainVerification.IsValid
            ? BackupIntegrityResult.Valid(integrityCheckResult, chainVerification)
            : BackupIntegrityResult.Invalid(
                $"Audit chain verification failed at sequence {chainVerification.FirstInvalidSequenceNumber}: {chainVerification.Reason}",
                integrityCheckResult,
                chainVerification);
    }

    /// <summary>
    /// The other half of stage 40's "rollback": restores the live database from
    /// <paramref name="backupPath"/>, refusing to do so unless <see cref="VerifyBackupIntegrityAsync"/>
    /// first confirms the backup is both a structurally sound SQLite file and an unbroken audit
    /// chain — restoring a corrupt or tampered backup would trade one bad state for another. The
    /// live database is replaced only after the backup is proven trustworthy, and the caller is
    /// responsible for ensuring no other connection is using the live database file while this
    /// runs (the same "stop the service, then restore" ordering an installer's rollback action
    /// must follow).
    /// </summary>
    public static async Task<BackupIntegrityResult> RestoreAsync(string backupPath, string liveDatabasePath, CancellationToken cancellationToken)
    {
        BackupIntegrityResult integrity = await VerifyBackupIntegrityAsync(backupPath, cancellationToken).ConfigureAwait(false);

        if (!integrity.IsValid)
        {
            return integrity;
        }

        string? directory = Path.GetDirectoryName(liveDatabasePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.Copy(backupPath, liveDatabasePath, overwrite: true);

        return integrity;
    }
}
