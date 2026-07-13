namespace TradingBot.Infrastructure.Notifications;

/// <summary>Configuration for <see cref="WebhookNotificationChannel"/>. Not vaulted: a webhook
/// URL is operator-supplied configuration, not a credential the way an API key/secret pair is —
/// if an operator's webhook URL happens to embed a token, that is the receiving service's own
/// convention, not something this codebase treats specially.</summary>
public sealed record WebhookNotificationOptions
{
    public bool Enabled { get; init; }

    public Uri? Url { get; init; }

    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(10);

    public static WebhookNotificationOptions Disabled { get; } = new() { Enabled = false };
}
