using TradingBot.Application.Diagnostics;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Tests.Diagnostics;

public sealed class DiagnosticsManifestBuilderTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static DiagnosticsManifestBuilder CreateSut(
        InMemoryStartupMarkerRepository startupMarkerRepository,
        InMemoryAuditLogRepository auditLogRepository,
        HeartbeatTracker? heartbeatTracker = null)
    {
        var readinessService = new ReadinessService(
            [new FakeReadinessCheck("A", ReadinessStatus.Healthy)], TimeProvider.System);
        ResourceSnapshot snapshot = ResourceSnapshot.Create(Now(), 5m, 100, 200, 400);

        return new DiagnosticsManifestBuilder(
            readinessService,
            heartbeatTracker ?? new HeartbeatTracker(),
            new FakeResourceMonitor(snapshot),
            startupMarkerRepository,
            auditLogRepository,
            TimeProvider.System);
    }

    [Fact]
    public async Task BuildAsync_ComposesEveryDiagnosticSourceIntoOneManifest()
    {
        var startupMarkerRepository = new InMemoryStartupMarkerRepository();
        await startupMarkerRepository.AppendAsync(StartupMarker.CreateForStartup(Now(), "1.0.0"), CancellationToken.None);
        var auditLogRepository = new InMemoryAuditLogRepository();
        await auditLogRepository.AppendAsync("Type", "payload", Now(), CancellationToken.None);

        DiagnosticsManifestBuilder sut = CreateSut(startupMarkerRepository, auditLogRepository);
        BotStateMachine botStateMachine = BotStateMachine.CreateInitializing(Now());

        DiagnosticsManifest manifest = await sut.BuildAsync(botStateMachine, "1.2.3", CancellationToken.None);

        manifest.ProcessVersion.Should().Be("1.2.3");
        manifest.BotState.Should().Be(botStateMachine.State.ToString());
        manifest.Readiness.OverallStatus.Should().Be(ReadinessStatus.Healthy);
        manifest.RecentStartupMarkers.Should().HaveCount(1);
        manifest.RecentAuditEntries.Should().HaveCount(1);
        manifest.Resources.CpuUsagePercent.Should().Be(5m);
    }

    [Fact]
    public async Task BuildAsync_WithNoStartupMarkersOrAuditEntriesYet_ProducesAnEmptyButValidManifest()
    {
        DiagnosticsManifestBuilder sut = CreateSut(new InMemoryStartupMarkerRepository(), new InMemoryAuditLogRepository());
        BotStateMachine botStateMachine = BotStateMachine.CreateInitializing(Now());

        DiagnosticsManifest manifest = await sut.BuildAsync(botStateMachine, "1.0.0", CancellationToken.None);

        manifest.RecentStartupMarkers.Should().BeEmpty();
        manifest.RecentAuditEntries.Should().BeEmpty();
    }

    [Fact]
    public async Task BuildAsync_WithoutAHeartbeatRecordedYet_ReportsNotLive()
    {
        DiagnosticsManifestBuilder sut = CreateSut(new InMemoryStartupMarkerRepository(), new InMemoryAuditLogRepository());
        BotStateMachine botStateMachine = BotStateMachine.CreateInitializing(Now());

        DiagnosticsManifest manifest = await sut.BuildAsync(botStateMachine, "1.0.0", CancellationToken.None);

        manifest.Liveness.IsLive.Should().BeFalse();
    }

    [Fact]
    public async Task BuildAsync_WithMoreThanFiveStartupMarkers_ReturnsOnlyTheFiveMostRecent()
    {
        var startupMarkerRepository = new InMemoryStartupMarkerRepository();
        for (int i = 0; i < 8; i++)
        {
            await startupMarkerRepository.AppendAsync(
                StartupMarker.CreateForStartup(Instant.FromUtc(DateTimeOffset.UtcNow.AddSeconds(i)), $"1.0.{i}"),
                CancellationToken.None);
        }

        DiagnosticsManifestBuilder sut = CreateSut(startupMarkerRepository, new InMemoryAuditLogRepository());
        BotStateMachine botStateMachine = BotStateMachine.CreateInitializing(Now());

        DiagnosticsManifest manifest = await sut.BuildAsync(botStateMachine, "1.0.0", CancellationToken.None);

        manifest.RecentStartupMarkers.Should().HaveCount(5);
    }

    [Fact]
    public async Task BuildAsync_WithMoreThanTwentyAuditEntries_ReturnsOnlyTheTwentyMostRecent()
    {
        var auditLogRepository = new InMemoryAuditLogRepository();
        for (int i = 0; i < 25; i++)
        {
            await auditLogRepository.AppendAsync("Type", $"payload-{i}", Now(), CancellationToken.None);
        }

        DiagnosticsManifestBuilder sut = CreateSut(new InMemoryStartupMarkerRepository(), auditLogRepository);
        BotStateMachine botStateMachine = BotStateMachine.CreateInitializing(Now());

        DiagnosticsManifest manifest = await sut.BuildAsync(botStateMachine, "1.0.0", CancellationToken.None);

        manifest.RecentAuditEntries.Should().HaveCount(20);
        manifest.RecentAuditEntries.Select(e => e.Payload).Should().Contain("payload-24");
        manifest.RecentAuditEntries.Select(e => e.Payload).Should().NotContain("payload-0");
    }
}
