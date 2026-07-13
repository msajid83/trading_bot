using TradingBot.Domain.Alerts;

namespace TradingBot.Application.Notifications;

/// <summary>
/// Port over one outbound notification medium (Windows toast, email, Telegram, a generic
/// webhook, or an optional WhatsApp-compatible endpoint). Every implementation must fail
/// gracefully — network/credential/configuration problems become a
/// <see cref="NotificationSendResult.Failed"/>, never an unhandled exception, so
/// <see cref="NotificationDispatcher"/> can fan an <see cref="Alert"/> out to every configured
/// channel without one channel's failure hiding the others' results.
/// </summary>
public interface INotificationChannel
{
    /// <summary>A short, stable name for this channel (e.g. "Telegram", "Email") — used in
    /// <see cref="AlertDispatchResult"/> so an operator can see exactly which channels an alert
    /// did and didn't reach.</summary>
    public string ChannelName { get; }

    public Task<NotificationSendResult> SendAsync(Alert alert, CancellationToken cancellationToken);
}
