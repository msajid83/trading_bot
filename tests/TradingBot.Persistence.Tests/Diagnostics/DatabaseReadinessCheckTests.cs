using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;
using TradingBot.Persistence.Diagnostics;

namespace TradingBot.Persistence.Tests.Diagnostics;

/// <summary>Integration tests against a real SQLite database file, mirroring the isolated
/// temp-file pattern used by the other Persistence.Tests classes.</summary>
public sealed class DatabaseReadinessCheckTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"TradingBotReadinessTests_{Guid.NewGuid():N}.db");

    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public async Task CheckAsync_AgainstAMigratedDatabase_IsHealthy()
    {
        DbContextOptions<TradingBotDbContext> options = new DbContextOptionsBuilder<TradingBotDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        var contextFactory = new TradingBotDbContextFactory(options);

        using (TradingBotDbContext context = contextFactory.CreateDbContext())
        {
            context.Database.Migrate();
        }

        var sut = new DatabaseReadinessCheck(contextFactory);

        ReadinessCheckResult result = await sut.CheckAsync(Now(), CancellationToken.None);

        result.Name.Should().Be("Database");
        result.Status.Should().Be(ReadinessStatus.Healthy);

        SqliteConnection.ClearAllPools();
    }

    [Fact]
    public async Task CheckAsync_AgainstAnUnreachableDatabaseFile_IsUnhealthyRatherThanThrowing()
    {
        // A directory that doesn't exist as a path component makes the SQLite file unopenable —
        // exactly the "database ... failure" scenario docs_governance/09_Operational_Safety_Policy.md
        // requires the platform to detect, not crash on.
        string unreachablePath = Path.Combine(
            Path.GetTempPath(), $"TradingBotDoesNotExist_{Guid.NewGuid():N}", "nested", "unreachable.db");
        DbContextOptions<TradingBotDbContext> options = new DbContextOptionsBuilder<TradingBotDbContext>()
            .UseSqlite($"Data Source={unreachablePath};Mode=ReadOnly")
            .Options;
        var contextFactory = new TradingBotDbContextFactory(options);
        var sut = new DatabaseReadinessCheck(contextFactory);

        ReadinessCheckResult result = await sut.CheckAsync(Now(), CancellationToken.None);

        result.Status.Should().Be(ReadinessStatus.Unhealthy);
        result.Detail.Should().NotBeNullOrWhiteSpace();

        SqliteConnection.ClearAllPools();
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
