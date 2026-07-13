namespace TradingBot.Infrastructure.Notifications;

/// <summary>Configuration for <see cref="SmtpEmailNotificationChannel"/>. SMTP credentials are a
/// genuine secret and are read from <see cref="Application.Security.ISecretVault"/> under
/// <see cref="SmtpCredentialReader"/>'s vault keys, never stored here.</summary>
public sealed record EmailNotificationOptions
{
    public bool Enabled { get; init; }

    public string? SmtpHost { get; init; }

    public int SmtpPort { get; init; } = 587;

    public bool UseSsl { get; init; } = true;

    public string? FromAddress { get; init; }

    public string? ToAddress { get; init; }

    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(15);

    public static EmailNotificationOptions Disabled { get; } = new() { Enabled = false };
}
