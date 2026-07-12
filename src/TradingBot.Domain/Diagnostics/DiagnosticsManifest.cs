using TradingBot.Domain.Audit;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Diagnostics;

/// <summary>The secret-free summary written as <c>manifest.json</c> inside a diagnostics bundle —
/// everything an operator or support engineer needs to triage an incident without needing shell
/// access to the machine. Deliberately carries only facts already safe to log (process/bot
/// state, readiness, resource usage, startup-marker and audit-entry history); it must never be
/// extended with a field that could hold a secret, which is why every field here is itself
/// built from other secret-free domain types rather than an arbitrary object graph.</summary>
public sealed record DiagnosticsManifest
{
    private DiagnosticsManifest(
        Instant generatedAtUtc,
        string processVersion,
        string botState,
        ReadinessReport readiness,
        LivenessStatus liveness,
        ResourceSnapshot resources,
        IReadOnlyList<StartupMarker> recentStartupMarkers,
        IReadOnlyList<AuditEntry> recentAuditEntries)
    {
        GeneratedAtUtc = generatedAtUtc;
        ProcessVersion = processVersion;
        BotState = botState;
        Readiness = readiness;
        Liveness = liveness;
        Resources = resources;
        RecentStartupMarkers = recentStartupMarkers;
        RecentAuditEntries = recentAuditEntries;
    }

    public Instant GeneratedAtUtc { get; }

    public string ProcessVersion { get; }

    public string BotState { get; }

    public ReadinessReport Readiness { get; }

    public LivenessStatus Liveness { get; }

    public ResourceSnapshot Resources { get; }

    public IReadOnlyList<StartupMarker> RecentStartupMarkers { get; }

    public IReadOnlyList<AuditEntry> RecentAuditEntries { get; }

    public static DiagnosticsManifest Create(
        Instant generatedAtUtc,
        string processVersion,
        string botState,
        ReadinessReport readiness,
        LivenessStatus liveness,
        ResourceSnapshot resources,
        IReadOnlyList<StartupMarker> recentStartupMarkers,
        IReadOnlyList<AuditEntry> recentAuditEntries)
    {
        Guard.AgainstNullOrWhiteSpace(processVersion, nameof(processVersion));
        Guard.AgainstNullOrWhiteSpace(botState, nameof(botState));
        Guard.AgainstNull(readiness, nameof(readiness));
        Guard.AgainstNull(liveness, nameof(liveness));
        Guard.AgainstNull(resources, nameof(resources));
        Guard.AgainstNull(recentStartupMarkers, nameof(recentStartupMarkers));
        Guard.AgainstNull(recentAuditEntries, nameof(recentAuditEntries));

        return new DiagnosticsManifest(
            generatedAtUtc, processVersion, botState, readiness, liveness, resources,
            recentStartupMarkers, recentAuditEntries);
    }
}
