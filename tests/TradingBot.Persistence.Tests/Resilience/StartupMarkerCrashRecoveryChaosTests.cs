using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Primitives;
using TradingBot.Persistence;
using TradingBot.Persistence.StartupMarkers;

namespace TradingBot.Persistence.Tests.Resilience;

/// <summary>
/// Simulates repeated process-kill/restart cycles against a real SQLite database — the scenario
/// <c>StartupMarkers.StartupMarkerRepositoryTests</c> covers for a single run, extended here to
/// several consecutive crash/clean cycles in a row, the way a genuinely flaky host (container
/// OOM-killer, transient VM eviction) would actually behave over time.
/// </summary>
public sealed class StartupMarkerCrashRecoveryChaosTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"TradingBotCrashChaosTests_{Guid.NewGuid():N}.db");
    private readonly TradingBotDbContextFactory _contextFactory;

    public StartupMarkerCrashRecoveryChaosTests()
    {
        DbContextOptions<TradingBotDbContext> options = new DbContextOptionsBuilder<TradingBotDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;

        _contextFactory = new TradingBotDbContextFactory(options);

        using TradingBotDbContext context = _contextFactory.CreateDbContext();
        context.Database.Migrate();
    }

    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    // ---- Chaos: several kill-without-clean-shutdown cycles in a row, each correctly detected ----

    [Fact]
    public async Task RepeatedCrashCycles_EachRunDetectsThePreviousRunAsUnclean()
    {
        var repository = new StartupMarkerRepository(_contextFactory);

        for (int cycle = 0; cycle < 5; cycle++)
        {
            StartupMarker? previous = await repository.GetMostRecentAsync(CancellationToken.None);
            bool previousWasUnclean = StartupMarker.DetermineIfPreviousShutdownWasUnclean(previous);

            if (cycle == 0)
            {
                previousWasUnclean.Should().BeFalse("there is no previous run on the very first startup ever");
            }
            else
            {
                previousWasUnclean.Should().BeTrue($"cycle {cycle}'s predecessor was killed without a clean shutdown");
            }

            // This run starts, then is "killed" — no WithCleanShutdown/UpdateAsync call ever happens.
            StartupMarker thisRun = StartupMarker.CreateForStartup(Now(), $"1.0.{cycle}");
            await repository.AppendAsync(thisRun, CancellationToken.None);
        }

        IReadOnlyList<StartupMarker> history = await repository.GetRecentAsync(10, CancellationToken.None);
        history.Should().HaveCount(5);
        history.Should().OnlyContain(m => !m.IsCleanShutdown, "every simulated run in this chaos scenario was killed, never cleanly shut down");
    }

    // ---- Recovery: a clean shutdown correctly breaks the unclean streak ----

    [Fact]
    public async Task CrashThenACleanRunThenAnotherCrash_OnlyTheCrashedRunsAreFlaggedUnclean()
    {
        var repository = new StartupMarkerRepository(_contextFactory);

        // Run 1: crashes.
        StartupMarker run1 = StartupMarker.CreateForStartup(Now(), "1.0.0");
        await repository.AppendAsync(run1, CancellationToken.None);

        // Run 2: detects run 1's crash, then shuts down cleanly.
        StartupMarker? beforeRun2 = await repository.GetMostRecentAsync(CancellationToken.None);
        StartupMarker.DetermineIfPreviousShutdownWasUnclean(beforeRun2).Should().BeTrue();

        StartupMarker run2 = StartupMarker.CreateForStartup(Now(), "1.0.1");
        await repository.AppendAsync(run2, CancellationToken.None);
        await repository.UpdateAsync(run2.WithCleanShutdown(Now()), CancellationToken.None);

        // Run 3: must see run 2's *clean* shutdown, not run 1's crash — recovery genuinely happened.
        StartupMarker? beforeRun3 = await repository.GetMostRecentAsync(CancellationToken.None);
        StartupMarker.DetermineIfPreviousShutdownWasUnclean(beforeRun3).Should().BeFalse();

        // Run 3 then crashes again.
        StartupMarker run3 = StartupMarker.CreateForStartup(Now(), "1.0.2");
        await repository.AppendAsync(run3, CancellationToken.None);

        StartupMarker? beforeRun4 = await repository.GetMostRecentAsync(CancellationToken.None);
        StartupMarker.DetermineIfPreviousShutdownWasUnclean(beforeRun4).Should().BeTrue();
    }

    // ---- Failure: a "best-effort" clean-shutdown update racing process death never corrupts history ----

    [Fact]
    public async Task CleanShutdownUpdateNeverAttempted_LeavesTheDirtyMarkerAsTheOnlyRecord()
    {
        // Models Worker.StopAsync's own documented limitation: if the process dies before the
        // clean-shutdown update completes, the marker is permanently left dirty — this is by
        // design (fail closed on ambiguity), not a bug to work around.
        var repository = new StartupMarkerRepository(_contextFactory);
        StartupMarker marker = StartupMarker.CreateForStartup(Now(), "1.0.0");
        await repository.AppendAsync(marker, CancellationToken.None);

        StartupMarker? loaded = await repository.GetMostRecentAsync(CancellationToken.None);

        loaded!.IsCleanShutdown.Should().BeFalse();
        loaded.CleanShutdownAtUtc.Should().BeNull();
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
