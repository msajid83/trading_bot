namespace TradingBot.Infrastructure.Notifications;

/// <summary>Configuration for <see cref="TelegramNotificationChannel"/>. The bot token is a
/// genuine secret (anyone holding it can post as the bot) and is read from
/// <see cref="Application.Security.ISecretVault"/> under
/// <see cref="TelegramBotCredentialReader.BotTokenVaultKey"/>, never stored here; the chat id is
/// just a destination, not a credential, so it lives in ordinary configuration.</summary>
public sealed record TelegramNotificationOptions
{
    public bool Enabled { get; init; }

    public string? ChatId { get; init; }

    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(10);

    public static TelegramNotificationOptions Disabled { get; } = new() { Enabled = false };
}
