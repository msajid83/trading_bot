using Microsoft.EntityFrameworkCore;
using TradingBot.Domain.Primitives;
using TradingBot.Persistence;
using TradingBot.Persistence.Audit;
using TradingBot.Persistence.Backup;
using TradingBot.Persistence.Options;

namespace TradingBot.Persistence.Tests.Backup;

public sealed class SqliteBackupServiceTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"TradingBotBackupTests_{Guid.NewGuid():N}.db");
    private readonly string _backupPath;
    private readonly TradingBotDbContextFactory _contextFactory;
    private readonly SqliteBackupService _sut;

    public SqliteBackupServiceTests()
    {
        _backupPath = Path.Combine(Path.GetTempPath(), $"TradingBotBackupTests_{Guid.NewGuid():N}.bak.db");

        DbContextOptions<TradingBotDbContext> options = new DbContextOptionsBuilder<TradingBotDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;

        _contextFactory = new TradingBotDbContextFactory(options);

        using (TradingBotDbContext context = _contextFactory.CreateDbContext())
        {
            context.Database.Migrate();
        }

        var persistenceOptions = new PersistenceOptions { DatabasePath = _dbPath };
        _sut = new SqliteBackupService(_contextFactory, persistenceOptions);
    }

    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public async Task BackupAsync_CreatesTheBackupFile()
    {
        await _sut.BackupAsync(_backupPath, CancellationToken.None);

        File.Exists(_backupPath).Should().BeTrue();
    }

    [Fact]
    public async Task BackupAsync_CapturesDataWrittenBeforeTheBackup()
    {
        var repository = new AuditLogRepository(_contextFactory);
        await repository.AppendAsync("Type", "before-backup", Now(), CancellationToken.None);

        await _sut.BackupAsync(_backupPath, CancellationToken.None);

        BackupIntegrityResult result = await SqliteBackupService.VerifyBackupIntegrityAsync(_backupPath, CancellationToken.None);
        result.IsValid.Should().BeTrue();
        result.ChainVerification!.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task BackupAsync_OverExistingFile_ReplacesIt()
    {
        await File.WriteAllTextAsync(_backupPath, "not a real database");

        await _sut.BackupAsync(_backupPath, CancellationToken.None);

        BackupIntegrityResult result = await SqliteBackupService.VerifyBackupIntegrityAsync(_backupPath, CancellationToken.None);
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task VerifyBackupIntegrityAsync_OnNonExistentFile_IsInvalid()
    {
        BackupIntegrityResult result = await SqliteBackupService.VerifyBackupIntegrityAsync(
            Path.Combine(Path.GetTempPath(), $"does-not-exist-{Guid.NewGuid():N}.db"), CancellationToken.None);

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task VerifyBackupIntegrityAsync_OnACorruptedFile_IsInvalid()
    {
        // Not a SQLite file at all — PRAGMA integrity_check must catch this before any audit
        // chain logic even runs.
        await File.WriteAllBytesAsync(_backupPath, [0x00, 0x01, 0x02, 0x03, 0x04]);

        BackupIntegrityResult result = await SqliteBackupService.VerifyBackupIntegrityAsync(_backupPath, CancellationToken.None);

        result.IsValid.Should().BeFalse();
        result.FailureReason.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task BackupThenVerify_DetectsTamperingAppliedToTheBackupAfterTheFact()
    {
        var repository = new AuditLogRepository(_contextFactory);
        await repository.AppendAsync("Type", "1", Now(), CancellationToken.None);
        await repository.AppendAsync("Type", "2", Now(), CancellationToken.None);
        await _sut.BackupAsync(_backupPath, CancellationToken.None);

        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_backupPath}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "UPDATE AuditLogEntries SET Payload = 'tampered-in-backup' WHERE SequenceNumber = 1;";
            await command.ExecuteNonQueryAsync();
        }

        BackupIntegrityResult result = await SqliteBackupService.VerifyBackupIntegrityAsync(_backupPath, CancellationToken.None);

        result.IsValid.Should().BeFalse();
        result.ChainVerification!.IsValid.Should().BeFalse();
        result.ChainVerification.FirstInvalidSequenceNumber.Should().Be(1);
    }

    // ---- RestoreAsync ----

    [Fact]
    public async Task RestoreAsync_ValidBackup_CopiesItOverTheLiveDatabase()
    {
        var repository = new AuditLogRepository(_contextFactory);
        await repository.AppendAsync("Type", "before-restore", Now(), CancellationToken.None);
        await _sut.BackupAsync(_backupPath, CancellationToken.None);

        string restoreTargetPath = Path.Combine(Path.GetTempPath(), $"TradingBotBackupTests_{Guid.NewGuid():N}.restored.db");
        try
        {
            BackupIntegrityResult result = await SqliteBackupService.RestoreAsync(_backupPath, restoreTargetPath, CancellationToken.None);

            result.IsValid.Should().BeTrue();
            File.Exists(restoreTargetPath).Should().BeTrue();
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(restoreTargetPath))
            {
                File.Delete(restoreTargetPath);
            }
        }
    }

    [Fact]
    public async Task RestoreAsync_CorruptedBackup_RefusesAndDoesNotTouchTheLiveDatabase()
    {
        await File.WriteAllBytesAsync(_backupPath, [0x00, 0x01, 0x02, 0x03, 0x04]);
        string restoreTargetPath = Path.Combine(Path.GetTempPath(), $"TradingBotBackupTests_{Guid.NewGuid():N}.restored.db");

        BackupIntegrityResult result = await SqliteBackupService.RestoreAsync(_backupPath, restoreTargetPath, CancellationToken.None);

        result.IsValid.Should().BeFalse();
        File.Exists(restoreTargetPath).Should().BeFalse("a corrupted backup must never be copied over the live database path");
    }

    [Fact]
    public async Task RestoreAsync_NonExistentBackup_ReturnsInvalidWithoutThrowing()
    {
        string missingBackupPath = Path.Combine(Path.GetTempPath(), $"does-not-exist-{Guid.NewGuid():N}.db");
        string restoreTargetPath = Path.Combine(Path.GetTempPath(), $"TradingBotBackupTests_{Guid.NewGuid():N}.restored.db");

        BackupIntegrityResult result = await SqliteBackupService.RestoreAsync(missingBackupPath, restoreTargetPath, CancellationToken.None);

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task RestoreAsync_TamperedBackup_RefusesRestore()
    {
        var repository = new AuditLogRepository(_contextFactory);
        await repository.AppendAsync("Type", "1", Now(), CancellationToken.None);
        await _sut.BackupAsync(_backupPath, CancellationToken.None);

        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_backupPath}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "UPDATE AuditLogEntries SET Payload = 'tampered' WHERE SequenceNumber = 1;";
            await command.ExecuteNonQueryAsync();
        }

        string restoreTargetPath = Path.Combine(Path.GetTempPath(), $"TradingBotBackupTests_{Guid.NewGuid():N}.restored.db");

        BackupIntegrityResult result = await SqliteBackupService.RestoreAsync(_backupPath, restoreTargetPath, CancellationToken.None);

        result.IsValid.Should().BeFalse();
        File.Exists(restoreTargetPath).Should().BeFalse();
    }

    [Fact]
    public void GetDefaultBackupPath_PlacesFileInABackupsSubdirectoryNextToTheDatabase()
    {
        DateTimeOffset at = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

        string path = _sut.GetDefaultBackupPath(at);

        Path.GetDirectoryName(path).Should().EndWith("backups");
        path.Should().Contain("20260102T030405Z");
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }

        if (File.Exists(_backupPath))
        {
            File.Delete(_backupPath);
        }
    }
}
