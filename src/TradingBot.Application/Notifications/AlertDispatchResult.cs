using TradingBot.Domain.Alerts;

namespace TradingBot.Application.Notifications;

/// <summary>The outcome of one <see cref="NotificationDispatcher.DispatchAsync"/> call.</summary>
public sealed record AlertDispatchResult(
    Alert Alert, bool Suppressed, IReadOnlyList<(string ChannelName, NotificationSendResult Result)> ChannelResults);
