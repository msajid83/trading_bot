using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Primitives;
using TradingBot.Persistence;
using TradingBot.Persistence.StartupMarkers;

namespace TradingBot.Persistence.Tests.StartupMarkers;

public sealed class StartupMarkerRepositoryTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"TradingBotMarkerRepoTests_{Guid.NewGuid():N}.db");
    private readonly TradingBotDbContextFactory _contextFactory;

    public StartupMarkerRepositoryTests()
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
    public async Task GetMostRecentAsync_WithNoMarkersYet_ReturnsNull()
    {
        var repository = new StartupMarkerRepository(_contextFactory);

        (await repository.GetMostRecentAsync(CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task AppendAsync_ThenGetMostRecentAsync_RoundTrips()
    {
        var repository = new StartupMarkerRepository(_contextFactory);
        StartupMarker marker = StartupMarker.CreateForStartup(Now(), "1.2.3");

        await repository.AppendAsync(marker, CancellationToken.None);
        StartupMarker? loaded = await repository.GetMostRecentAsync(CancellationToken.None);

        loaded.Should().NotBeNull();
        loaded!.Id.Should().Be(marker.Id);
        loaded.IsCleanShutdown.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateAsync_MarksTheSameRowClean()
    {
        var repository = new StartupMarkerRepository(_contextFactory);
        StartupMarker marker = StartupMarker.CreateForStartup(Now(), "1.0.0");
        await repository.AppendAsync(marker, CancellationToken.None);

        await repository.UpdateAsync(marker.WithCleanShutdown(Now()), CancellationToken.None);
        StartupMarker? loaded = await repository.GetMostRecentAsync(CancellationToken.None);

        loaded!.Id.Should().Be(marker.Id);
        loaded.IsCleanShutdown.Should().BeTrue();
        loaded.CleanShutdownAtUtc.Should().NotBeNull();
    }

    [Fact]
    public async Task UpdateAsync_ForUnknownId_Throws()
    {
        var repository = new StartupMarkerRepository(_contextFactory);
        StartupMarker neverAppended = StartupMarker.CreateForStartup(Now(), "1.0.0");

        Func<Task> act = () => repository.UpdateAsync(neverAppended.WithCleanShutdown(Now()), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task GetMostRecentAsync_WithMultipleMarkers_ReturnsTheLatestByStartedAtUtc()
    {
        var repository = new StartupMarkerRepository(_contextFactory);
        Instant earlier = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        Instant later = Instant.FromUtc(new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero));

        StartupMarker olderRun = StartupMarker.CreateForStartup(earlier, "1.0.0");
        StartupMarker newerRun = StartupMarker.CreateForStartup(later, "1.0.1");
        await repository.AppendAsync(olderRun, CancellationToken.None);
        await repository.AppendAsync(newerRun, CancellationToken.None);

        StartupMarker? mostRecent = await repository.GetMostRecentAsync(CancellationToken.None);

        mostRecent!.Id.Should().Be(newerRun.Id);
    }

    [Fact]
    public async Task AppendAsync_PreservesFullHistoryAcrossMultipleRuns()
    {
        // Every process start is its own row — the crash-detection history is retained, not
        // overwritten, so an operator can see the full startup/shutdown timeline.
        var repository = new StartupMarkerRepository(_contextFactory);
        await repository.AppendAsync(StartupMarker.CreateForStartup(Now(), "1.0.0"), CancellationToken.None);
        await repository.AppendAsync(StartupMarker.CreateForStartup(Now(), "1.0.1"), CancellationToken.None);
        await repository.AppendAsync(StartupMarker.CreateForStartup(Now(), "1.0.2"), CancellationToken.None);

        using TradingBotDbContext context = _contextFactory.CreateDbContext();
        (await context.StartupMarkers.CountAsync()).Should().Be(3);
    }

    [Fact]
    public async Task GetRecentAsync_WithNoMarkersYet_ReturnsEmpty()
    {
        var repository = new StartupMarkerRepository(_contextFactory);

        (await repository.GetRecentAsync(5, CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task GetRecentAsync_ReturnsNewestFirst()
    {
        var repository = new StartupMarkerRepository(_contextFactory);
        Instant earlier = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        Instant later = Instant.FromUtc(new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero));
        StartupMarker olderRun = StartupMarker.CreateForStartup(earlier, "1.0.0");
        StartupMarker newerRun = StartupMarker.CreateForStartup(later, "1.0.1");
        await repository.AppendAsync(olderRun, CancellationToken.None);
        await repository.AppendAsync(newerRun, CancellationToken.None);

        IReadOnlyList<StartupMarker> recent = await repository.GetRecentAsync(5, CancellationToken.None);

        recent.Should().HaveCount(2);
        recent[0].Id.Should().Be(newerRun.Id);
        recent[1].Id.Should().Be(olderRun.Id);
    }

    [Fact]
    public async Task GetRecentAsync_WithFewerMarkersThanRequested_ReturnsAllOfThem()
    {
        var repository = new StartupMarkerRepository(_contextFactory);
        await repository.AppendAsync(StartupMarker.CreateForStartup(Now(), "1.0.0"), CancellationToken.None);

        IReadOnlyList<StartupMarker> recent = await repository.GetRecentAsync(5, CancellationToken.None);

        recent.Should().HaveCount(1);
    }

    [Fact]
    public async Task GetRecentAsync_WithMoreMarkersThanRequested_ReturnsOnlyTheRequestedCount()
    {
        var repository = new StartupMarkerRepository(_contextFactory);
        for (int i = 0; i < 5; i++)
        {
            await repository.AppendAsync(
                StartupMarker.CreateForStartup(Instant.FromUtc(DateTimeOffset.UtcNow.AddSeconds(i)), $"1.0.{i}"),
                CancellationToken.None);
        }

        IReadOnlyList<StartupMarker> recent = await repository.GetRecentAsync(2, CancellationToken.None);

        recent.Should().HaveCount(2);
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
