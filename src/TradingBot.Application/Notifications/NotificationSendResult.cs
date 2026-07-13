namespace TradingBot.Application.Notifications;

/// <summary>One channel's outcome for one <see cref="Domain.Alerts.Alert"/> delivery attempt.</summary>
public sealed record NotificationSendResult(bool Success, string? ErrorMessage)
{
    public static NotificationSendResult Ok() => new(true, null);

    public static NotificationSendResult Failed(string errorMessage) => new(false, errorMessage);
}
