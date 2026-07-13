using TradingBot.Application.Notifications;
using TradingBot.Domain.Alerts;

namespace TradingBot.Application.Tests.Notifications;

internal sealed class FakeNotificationChannel(string channelName) : INotificationChannel
{
    public NotificationSendResult ResultToReturn { get; set; } = NotificationSendResult.Ok();

    public Exception? ExceptionToThrow { get; set; }

    public List<Alert> ReceivedAlerts { get; } = [];

    public string ChannelName => channelName;

    public Task<NotificationSendResult> SendAsync(Alert alert, CancellationToken cancellationToken)
    {
        ReceivedAlerts.Add(alert);

        if (ExceptionToThrow is not null)
        {
            throw ExceptionToThrow;
        }

        return Task.FromResult(ResultToReturn);
    }
}
