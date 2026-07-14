using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TradingBot.Domain.Audit;
using TradingBot.Domain.Primitives;
using TradingBot.Persistence.Audit;
using TradingBot.Persistence.Backup;
using TradingBot.Persistence.Options;

namespace TradingBot.Persistence.Tests.Resilience;

/// <summary>
/// Chaos-style coverage for disk/database failure scenarios beyond
/// <c>Audit.AuditLogRepositoryTests</c> and <c>Backup.SqliteBackupServiceTests</c>: tampering
/// applied directly to the *live* database (not a backup file) and detected end-to-end through
/// <see cref="AuditLogRepository.VerifyChainIntegrityAsync"/> — the exact real dependency
/// <c>Application.Audit.AuditIntegrityMonitor</c> calls in production — plus a backup attempted
/// against a destination that cannot be created at all.
/// </summary>
public sealed class DatabaseFailureChaosTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"TradingBotDbFailureChaosTests_{Guid.NewGuid():N}.db");
    private readonly TradingBotDbContextFactory _contextFactory;

    public DatabaseFailureChaosTests()
    {
        DbContextOptions<TradingBotDbContext> options = new DbContextOptionsBuilder<TradingBotDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;

        _contextFactory = new TradingBotDbContextFactory(options);

        using TradingBotDbContext context = _contextFactory.CreateDbContext();
        context.Database.Migrate();
    }

    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    // ---- Failure: live-database tampering detected end to end through the repository ----

    [Fact]
    public async Task VerifyChainIntegrityAsync_LiveDatabaseRowTamperedDirectly_DetectsTheBreak()
    {
        var repository = new AuditLogRepository(_contextFactory);
        await repository.AppendAsync("Type", "1", Now(), CancellationToken.None);
        await repository.AppendAsync("Type", "2", Now(), CancellationToken.None);
        await repository.AppendAsync("Type", "3", Now(), CancellationToken.None);

        await using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "UPDATE AuditLogEntries SET Payload = 'tampered-directly-in-live-db' WHERE SequenceNumber = 2;";
            await command.ExecuteNonQueryAsync();
        }

        AuditChainVerification verification = await repository.VerifyChainIntegrityAsync(CancellationToken.None);

        verification.IsValid.Should().BeFalse();
        verification.FirstInvalidSequenceNumber.Should().Be(2);
    }

    [Fact]
    public async Task VerifyChainIntegrityAsync_LiveDatabaseRowDeletedEntirely_DetectsTheBrokenLink()
    {
        var repository = new AuditLogRepository(_contextFactory);
        await repository.AppendAsync("Type", "1", Now(), CancellationToken.None);
        await repository.AppendAsync("Type", "2", Now(), CancellationToken.None);
        await repository.AppendAsync("Type", "3", Now(), CancellationToken.None);

        await using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM AuditLogEntries WHERE SequenceNumber = 2;";
            await command.ExecuteNonQueryAsync();
        }

        AuditChainVerification verification = await repository.VerifyChainIntegrityAsync(CancellationToken.None);

        verification.IsValid.Should().BeFalse("removing an entry breaks sequence 3's link to its (now-missing) predecessor");
    }

    [Fact]
    public async Task VerifyChainIntegrityAsync_NoTampering_RemainsValidAcrossManyRepeatedChecks()
    {
        var repository = new AuditLogRepository(_contextFactory);
        for (int i = 0; i < 50; i++)
        {
            await repository.AppendAsync("Type", $"payload-{i}", Now(), CancellationToken.None);
        }

        for (int i = 0; i < 20; i++)
        {
            AuditChainVerification verification = await repository.VerifyChainIntegrityAsync(CancellationToken.None);
            verification.IsValid.Should().BeTrue();
        }
    }

    // ---- Failure: backup to a destination that cannot possibly be created ----

    [Fact]
    public async Task BackupAsync_ToAnInvalidDestinationPath_PropagatesRatherThanSilentlyFailing()
    {
        var sut = new SqliteBackupService(_contextFactory, new PersistenceOptions { DatabasePath = _dbPath });

        // A parent path segment that is itself an existing file (not a directory) can never be
        // created as a directory — a deterministic, platform-portable way to force
        // Directory.CreateDirectory to fail, unlike embedding invalid path characters (which
        // SQLite's own path handling may tolerate differently across platforms).
        string fileMasqueradingAsADirectory = Path.Combine(Path.GetTempPath(), $"TradingBotDbFailureChaosTests_{Guid.NewGuid():N}.notadir");
        await File.WriteAllTextAsync(fileMasqueradingAsADirectory, "this is a file, not a directory");

        try
        {
            string invalidPath = Path.Combine(fileMasqueradingAsADirectory, "backup.db");

            Func<Task> act = () => sut.BackupAsync(invalidPath, CancellationToken.None);

            await act.Should().ThrowAsync<Exception>("a backup that cannot be written must fail loudly, not silently succeed with no file written");
        }
        finally
        {
            File.Delete(fileMasqueradingAsADirectory);
        }
    }

    // ---- Recovery: a backup taken after tampering was already detected still captures a valid,
    // independently-verifiable snapshot going forward ----

    [Fact]
    public async Task BackupAsync_AfterDetectingLiveTampering_StillProducesAnIndependentlyVerifiableSnapshot()
    {
        var repository = new AuditLogRepository(_contextFactory);
        await repository.AppendAsync("Type", "1", Now(), CancellationToken.None);

        await using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "UPDATE AuditLogEntries SET Payload = 'tampered' WHERE SequenceNumber = 1;";
            await command.ExecuteNonQueryAsync();
        }

        (await repository.VerifyChainIntegrityAsync(CancellationToken.None)).IsValid.Should().BeFalse();

        // Taking a backup of an already-tampered live database is still a well-defined operation
        // — the backup should faithfully preserve the (now-invalid) chain state, not throw or
        // mask the problem.
        string backupPath = Path.Combine(Path.GetTempPath(), $"TradingBotDbFailureChaosTests_{Guid.NewGuid():N}.bak.db");
        try
        {
            var sut = new SqliteBackupService(_contextFactory, new PersistenceOptions { DatabasePath = _dbPath });
            await sut.BackupAsync(backupPath, CancellationToken.None);

            BackupIntegrityResult result = await SqliteBackupService.VerifyBackupIntegrityAsync(backupPath, CancellationToken.None);
            result.IsValid.Should().BeFalse("the backup must faithfully reflect the already-tampered chain, not silently repair it");
        }
        finally
        {
            SqliteConnection.ClearAllPools();

            if (File.Exists(backupPath))
            {
                File.Delete(backupPath);
            }
        }
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();

        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }
    }
}
