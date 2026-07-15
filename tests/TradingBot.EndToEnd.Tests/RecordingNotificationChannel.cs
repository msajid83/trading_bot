using TradingBot.Application.Notifications;
using TradingBot.Domain.Alerts;

namespace TradingBot.EndToEnd.Tests;

/// <summary>Records every <see cref="Alert"/> it is asked to send, so a scenario can assert an
/// emergency stop actually raised the alert it claims to, without depending on any real
/// webhook/Telegram/email/WhatsApp transport.</summary>
internal sealed class RecordingNotificationChannel : INotificationChannel
{
    private readonly List<Alert> _sent = [];
    private readonly Lock _lock = new();

    public string ChannelName => "Recording";

    public IReadOnlyList<Alert> Sent
    {
        get
        {
            lock (_lock)
            {
                return _sent.ToArray();
            }
        }
    }

    public Task<NotificationSendResult> SendAsync(Alert alert, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _sent.Add(alert);
        }

        return Task.FromResult(NotificationSendResult.Ok());
    }
}
