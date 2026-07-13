using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Alerts;

/// <summary>
/// One notifiable event, independent of how (or whether) it ends up delivered — a strategy/risk/
/// safety/reconciliation engine raises an <see cref="Alert"/> describing what happened;
/// <c>Application.Notifications.NotificationDispatcher</c> decides whether it is suppressed
/// (<c>AlertDeduplicator</c>) and which channels it reaches. <see cref="DedupeKey"/> is the
/// identity used for suppression — two alerts about the same underlying condition (e.g. "daily
/// loss limit exceeded" firing on consecutive ticks) share a key even though their
/// <see cref="Id"/>/<see cref="OccurredAtUtc"/> differ every time.
/// </summary>
public sealed record Alert
{
    private Alert(
        AlertId id, AlertSeverity severity, AlertCategory category, string dedupeKey, string title, string message, Instant occurredAtUtc)
    {
        Id = id;
        Severity = severity;
        Category = category;
        DedupeKey = dedupeKey;
        Title = title;
        Message = message;
        OccurredAtUtc = occurredAtUtc;
    }

    public AlertId Id { get; }

    public AlertSeverity Severity { get; }

    public AlertCategory Category { get; }

    public string DedupeKey { get; }

    public string Title { get; }

    public string Message { get; }

    public Instant OccurredAtUtc { get; }

    public static Alert Create(
        AlertSeverity severity, AlertCategory category, string dedupeKey, string title, string message, Instant occurredAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(dedupeKey, nameof(dedupeKey));
        Guard.AgainstNullOrWhiteSpace(title, nameof(title));
        Guard.AgainstNullOrWhiteSpace(message, nameof(message));

        return new Alert(AlertId.NewId(), severity, category, dedupeKey, title, message, occurredAtUtc);
    }
}
