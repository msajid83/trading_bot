using TradingBot.Domain.Alerts;

namespace TradingBot.Application.Notifications;

/// <summary>Bounded, in-memory record of every <see cref="Alert"/> <see cref="NotificationDispatcher"/>
/// has seen — including suppressed ones, so an operator reviewing the alerts panel can see the
/// full picture, not just what actually reached a channel. Durable persistence (surviving a
/// Service restart) is a future stage's concern, the same limitation
/// <c>Configuration.PolicyEngine</c>'s own in-memory history already carries.</summary>
public sealed class AlertHistory(int capacity = 200)
{
    private readonly Lock _lock = new();
    private readonly Queue<Alert> _alerts = new();

    public void Record(Alert alert)
    {
        lock (_lock)
        {
            _alerts.Enqueue(alert);

            if (_alerts.Count > capacity)
            {
                _alerts.Dequeue();
            }
        }
    }

    public IReadOnlyList<Alert> GetRecent()
    {
        lock (_lock)
        {
            return [.. _alerts];
        }
    }
}
