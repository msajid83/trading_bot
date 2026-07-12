using TradingBot.Domain.Audit;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Diagnostics;

public sealed class DiagnosticsManifestTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static ReadinessReport EmptyReadiness() => ReadinessReport.Create([], Now());

    private static LivenessStatus Liveness() => LivenessStatus.Evaluate(Now(), Now(), TimeSpan.FromSeconds(30));

    private static ResourceSnapshot Resources() => ResourceSnapshot.Create(Now(), 1m, 1, 1, 2);

    [Fact]
    public void Create_WithValidArguments_PopulatesAllFields()
    {
        Instant now = Now();
        ReadinessReport readiness = EmptyReadiness();
        LivenessStatus liveness = Liveness();
        ResourceSnapshot resources = Resources();
        StartupMarker marker = StartupMarker.CreateForStartup(now, "1.0.0");
        AuditEntry entry = AuditEntry.CreateFirst("Type", "payload", now);

        DiagnosticsManifest manifest = DiagnosticsManifest.Create(
            now, "1.0.0", "Running", readiness, liveness, resources, [marker], [entry]);

        manifest.GeneratedAtUtc.Should().Be(now);
        manifest.ProcessVersion.Should().Be("1.0.0");
        manifest.BotState.Should().Be("Running");
        manifest.Readiness.Should().Be(readiness);
        manifest.Liveness.Should().Be(liveness);
        manifest.Resources.Should().Be(resources);
        manifest.RecentStartupMarkers.Should().ContainSingle().Which.Should().Be(marker);
        manifest.RecentAuditEntries.Should().ContainSingle().Which.Should().Be(entry);
    }

    [Fact]
    public void Create_WithBlankProcessVersion_Throws()
    {
        Action act = () => DiagnosticsManifest.Create(
            Now(), " ", "Running", EmptyReadiness(), Liveness(), Resources(), [], []);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithBlankBotState_Throws()
    {
        Action act = () => DiagnosticsManifest.Create(
            Now(), "1.0.0", " ", EmptyReadiness(), Liveness(), Resources(), [], []);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithNullReadiness_Throws()
    {
        Action act = () => DiagnosticsManifest.Create(
            Now(), "1.0.0", "Running", null!, Liveness(), Resources(), [], []);

        act.Should().Throw<ArgumentNullException>();
    }
}
