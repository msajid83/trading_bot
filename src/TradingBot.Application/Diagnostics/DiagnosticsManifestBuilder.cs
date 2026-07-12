using TradingBot.Application.Persistence;
using TradingBot.Domain.Audit;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Diagnostics;

/// <summary>
/// Composes a <see cref="DiagnosticsManifest"/> from every diagnostic source already available
/// through Application-layer ports — readiness, liveness, resource usage, startup-marker
/// history, and recent audit entries. Deliberately has no file-system or compression knowledge;
/// that belongs to the Infrastructure-layer <see cref="IDiagnosticsBundleWriter"/> that consumes
/// this type's output.
/// </summary>
public sealed class DiagnosticsManifestBuilder(
    ReadinessService readinessService,
    HeartbeatTracker heartbeatTracker,
    IResourceMonitor resourceMonitor,
    IStartupMarkerRepository startupMarkerRepository,
    IAuditLogRepository auditLogRepository,
    TimeProvider timeProvider)
{
    private const int RecentStartupMarkerCount = 5;
    private const int RecentAuditEntryCount = 20;
    private static readonly TimeSpan LivenessStaleAfter = TimeSpan.FromSeconds(30);

    public async Task<DiagnosticsManifest> BuildAsync(
        BotStateMachine botStateMachine, string processVersion, CancellationToken cancellationToken)
    {
        Instant now = Instant.FromUtc(timeProvider.GetUtcNow());

        ReadinessReport readiness = await readinessService.GetReadinessAsync(cancellationToken).ConfigureAwait(false);
        LivenessStatus liveness = heartbeatTracker.GetLiveness(now, LivenessStaleAfter);
        ResourceSnapshot resources = await resourceMonitor.CaptureAsync(now, cancellationToken).ConfigureAwait(false);

        IReadOnlyList<StartupMarker> recentStartupMarkers = await startupMarkerRepository
            .GetRecentAsync(RecentStartupMarkerCount, cancellationToken).ConfigureAwait(false);

        IReadOnlyList<AuditEntry> allAuditEntries = await auditLogRepository
            .GetAllAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<AuditEntry> recentAuditEntries = [.. allAuditEntries.TakeLast(RecentAuditEntryCount)];

        return DiagnosticsManifest.Create(
            now, processVersion, botStateMachine.State.ToString(), readiness, liveness, resources,
            recentStartupMarkers, recentAuditEntries);
    }
}
