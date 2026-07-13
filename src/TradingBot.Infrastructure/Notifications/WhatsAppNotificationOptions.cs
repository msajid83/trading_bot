namespace TradingBot.Infrastructure.Notifications;

/// <summary>Configuration for <see cref="WhatsAppWebhookNotificationChannel"/> — the objective's
/// "optional" WhatsApp adapter, disabled by default. WhatsApp Business API providers (Meta Cloud
/// API, Twilio, ...) all expose a webhook-shaped HTTPS endpoint, so this reuses exactly
/// <see cref="WebhookNotificationChannel"/>'s request shape rather than integrating a specific
/// provider's SDK.</summary>
public sealed record WhatsAppNotificationOptions
{
    public bool Enabled { get; init; }

    public Uri? Url { get; init; }

    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(10);

    public static WhatsAppNotificationOptions Disabled { get; } = new() { Enabled = false };
}
