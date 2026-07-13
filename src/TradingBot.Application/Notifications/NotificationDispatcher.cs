using TradingBot.Domain.Alerts;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Notifications;

/// <summary>
/// Fans one <see cref="Alert"/> out to every configured <see cref="INotificationChannel"/>,
/// first checking <see cref="AlertDeduplicator"/> so a condition that keeps re-firing does not
/// spam every channel repeatedly. One channel throwing or failing never stops the others from
/// being attempted — the same "collect every outcome, don't stop at the first failure" discipline
/// <c>TradeControl.TradeControlService.TriggerEmergencyStopAsync</c> already established.
/// </summary>
public sealed class NotificationDispatcher(
    IEnumerable<INotificationChannel> channels, AlertDeduplicator deduplicator, AlertHistory history, TimeSpan suppressWindow)
{
    private readonly IReadOnlyList<INotificationChannel> _channels = [.. channels];

    public async Task<AlertDispatchResult> DispatchAsync(Alert alert, Instant now, CancellationToken cancellationToken)
    {
        Guard.AgainstNull(alert, nameof(alert));
        history.Record(alert);

        if (!deduplicator.ShouldSend(alert, now, suppressWindow))
        {
            return new AlertDispatchResult(alert, Suppressed: true, []);
        }

        var results = new List<(string, NotificationSendResult)>(_channels.Count);

        foreach (INotificationChannel channel in _channels)
        {
            NotificationSendResult result;

            try
            {
                result = await channel.SendAsync(alert, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                result = NotificationSendResult.Failed($"{channel.ChannelName} threw: {ex.Message}");
            }

            results.Add((channel.ChannelName, result));
        }

        return new AlertDispatchResult(alert, Suppressed: false, results);
    }
}
