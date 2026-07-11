using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TradingBot.Domain.Audit;
using TradingBot.Domain.Primitives;
using TradingBot.Persistence;
using TradingBot.Persistence.Audit;

namespace TradingBot.Persistence.Tests.Audit;

/// <summary>Integration tests against a real SQLite database file (docs_governance/06_Test_Strategy.md:
/// "integration" tests), mirroring the isolated-temp-resource pattern used by the DPAPI vault
/// (stage 04) and the file-based startup marker store (stage 05) tests.</summary>
public sealed class AuditLogRepositoryTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"TradingBotAuditTests_{Guid.NewGuid():N}.db");
    private readonly TradingBotDbContextFactory _contextFactory;

    public AuditLogRepositoryTests()
    {
        DbContextOptions<TradingBotDbContext> options = new DbContextOptionsBuilder<TradingBotDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;

        _contextFactory = new TradingBotDbContextFactory(options);

        using TradingBotDbContext context = _contextFactory.CreateDbContext();
        context.Database.Migrate();
    }

    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public async Task AppendAsync_FirstEntry_HasSequenceNumberOneAndNoPreviousHash()
    {
        var repository = new AuditLogRepository(_contextFactory);

        AuditEntry entry = await repository.AppendAsync("Type", "payload", Now(), CancellationToken.None);

        entry.SequenceNumber.Should().Be(1);
        entry.PreviousEntryHash.Should().BeNull();
    }

    [Fact]
    public async Task AppendAsync_SecondEntry_LinksToFirst()
    {
        var repository = new AuditLogRepository(_contextFactory);
        AuditEntry first = await repository.AppendAsync("Type", "1", Now(), CancellationToken.None);

        AuditEntry second = await repository.AppendAsync("Type", "2", Now(), CancellationToken.None);

        second.SequenceNumber.Should().Be(2);
        second.PreviousEntryHash.Should().Be(first.EntryHash);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsEntriesInSequenceOrder()
    {
        var repository = new AuditLogRepository(_contextFactory);
        await repository.AppendAsync("Type", "1", Now(), CancellationToken.None);
        await repository.AppendAsync("Type", "2", Now(), CancellationToken.None);
        await repository.AppendAsync("Type", "3", Now(), CancellationToken.None);

        IReadOnlyList<AuditEntry> all = await repository.GetAllAsync(CancellationToken.None);

        all.Should().HaveCount(3);
        all.Select(e => e.SequenceNumber).Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task GetAllAsync_OnEmptyLog_ReturnsEmpty()
    {
        var repository = new AuditLogRepository(_contextFactory);

        (await repository.GetAllAsync(CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task VerifyChainIntegrityAsync_UntamperedChain_IsValid()
    {
        var repository = new AuditLogRepository(_contextFactory);
        await repository.AppendAsync("Type", "1", Now(), CancellationToken.None);
        await repository.AppendAsync("Type", "2", Now(), CancellationToken.None);
        await repository.AppendAsync("Type", "3", Now(), CancellationToken.None);

        AuditChainVerification result = await repository.VerifyChainIntegrityAsync(CancellationToken.None);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task VerifyChainIntegrityAsync_AfterDirectRowTampering_DetectsIt()
    {
        // Simulates an attacker or a bug editing a row directly in the database, bypassing the
        // repository entirely — exactly the scenario the hash chain exists to catch.
        var repository = new AuditLogRepository(_contextFactory);
        await repository.AppendAsync("Type", "original", Now(), CancellationToken.None);
        await repository.AppendAsync("Type", "2", Now(), CancellationToken.None);

        await using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
        {
            await connection.OpenAsync();
            await using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "UPDATE AuditLogEntries SET Payload = 'tampered' WHERE SequenceNumber = 1;";
            await command.ExecuteNonQueryAsync();
        }

        AuditChainVerification result = await repository.VerifyChainIntegrityAsync(CancellationToken.None);

        result.IsValid.Should().BeFalse();
        result.FirstInvalidSequenceNumber.Should().Be(1);
    }

    [Fact]
    public async Task AppendAsync_ConcurrentAppends_ProduceAValidUnbrokenChain()
    {
        // Some concurrent appends may throw (a primary-key violation is the expected, fail-safe
        // outcome of losing the race — see AuditLogRepository's remarks); what must never happen
        // is a corrupted chain among the ones that do succeed.
        var repository = new AuditLogRepository(_contextFactory);

        var tasks = Enumerable.Range(0, 20)
            .Select(i => AppendIgnoringExpectedRaceFailuresAsync(repository, $"entry-{i}"));
        await Task.WhenAll(tasks);

        IReadOnlyList<AuditEntry> all = await repository.GetAllAsync(CancellationToken.None);
        all.Should().NotBeEmpty();
        all.Select(e => e.SequenceNumber).Should().OnlyHaveUniqueItems();

        AuditChainVerification result = await repository.VerifyChainIntegrityAsync(CancellationToken.None);
        result.IsValid.Should().BeTrue();
    }

    private static async Task AppendIgnoringExpectedRaceFailuresAsync(AuditLogRepository repository, string payload)
    {
        try
        {
            await repository.AppendAsync("Concurrent", payload, Now(), CancellationToken.None);
        }
        catch (DbUpdateException)
        {
            // Expected: this call lost the race for the next sequence number.
        }
    }

    public void Dispose()
    {
        // Microsoft.Data.Sqlite pools connections by connection string; a pooled connection
        // keeps the file open even after every DbContext using it has been disposed, which
        // fails the delete below on Windows unless the pool is cleared first.
        SqliteConnection.ClearAllPools();

        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }
    }
}
