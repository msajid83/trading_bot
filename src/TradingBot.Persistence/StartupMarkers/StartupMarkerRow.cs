namespace TradingBot.Persistence.StartupMarkers;

/// <summary>EF Core row shape for <c>TradingBot.Domain.Bot.StartupMarker</c>. See
/// <c>AuditLogEntryRow</c> for why this stays separate from the Domain type.</summary>
public sealed class StartupMarkerRow
{
    public Guid Id { get; set; }

    public DateTimeOffset StartedAtUtc { get; set; }

    public bool IsCleanShutdown { get; set; }

    public DateTimeOffset? CleanShutdownAtUtc { get; set; }

    public string ProcessVersion { get; set; } = string.Empty;
}
