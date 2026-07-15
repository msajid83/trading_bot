using Microsoft.EntityFrameworkCore;
using TradingBot.Application.Deployment;
using TradingBot.Persistence;
using TradingBot.Persistence.Backup;
using TradingBot.Persistence.Options;

namespace TradingBot.Persistence.Tests.Backup;

public sealed class SqliteBackupDatabasePortTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"TradingBotBackupPortTests_{Guid.NewGuid():N}.db");
    private readonly TradingBotDbContextFactory _contextFactory;
    private readonly SqliteBackupDatabasePort _sut;

    public SqliteBackupDatabasePortTests()
    {
        DbContextOptions<TradingBotDbContext> options = new DbContextOptionsBuilder<TradingBotDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;

        _contextFactory = new TradingBotDbContextFactory(options);

        using (TradingBotDbContext context = _contextFactory.CreateDbContext())
        {
            context.Database.Migrate();
        }

        var persistenceOptions = new PersistenceOptions { DatabasePath = _dbPath };
        var backupService = new SqliteBackupService(_contextFactory, persistenceOptions);
        _sut = new SqliteBackupDatabasePort(backupService, TimeProvider.System);
    }

    [Fact]
    public async Task BackupAsync_ValidDatabase_ReturnsTrue()
    {
        bool succeeded = await _sut.BackupAsync(CancellationToken.None);

        succeeded.Should().BeTrue();
    }

    [Fact]
    public async Task BackupAsync_ProducesAFileUnderTheBackupsSubdirectory()
    {
        await _sut.BackupAsync(CancellationToken.None);

        string backupsDirectory = Path.Combine(Path.GetDirectoryName(_dbPath)!, "backups");
        Directory.Exists(backupsDirectory).Should().BeTrue();
        Directory.GetFiles(backupsDirectory).Should().ContainSingle();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }

        string backupsDirectory = Path.Combine(Path.GetDirectoryName(_dbPath)!, "backups");
        if (Directory.Exists(backupsDirectory))
        {
            Directory.Delete(backupsDirectory, recursive: true);
        }
    }
}
