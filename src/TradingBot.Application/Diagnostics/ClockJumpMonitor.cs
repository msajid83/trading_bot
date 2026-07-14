using TradingBot.Application.Notifications;
using TradingBot.Domain.Alerts;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Diagnostics;

/// <summary>
/// Wraps <see cref="ClockJumpDetector"/> with the same "detect, then raise a Critical alert
/// through the notification pipeline" shape <c>Audit.AuditIntegrityMonitor</c> already
/// established for audit-chain tamper detection — a different underlying condition, the same
/// "a previously-built detector needs a live caller and a way to tell an operator" pattern.
/// </summary>
public sealed class ClockJumpMonitor(ClockJumpDetector clockJumpDetector, NotificationDispatcher notificationDispatcher)
{
    public async Task<ClockJumpFinding?> CheckAsync(Instant now, CancellationToken cancellationToken)
    {
        ClockJumpFinding? finding = clockJumpDetector.Observe(now);

        if (finding is not null)
        {
            Alert alert = Alert.Create(
                AlertSeverity.Critical, AlertCategory.System, dedupeKey: "SystemClockJump",
                title: "System clock jump detected",
                message: $"Clock moved {finding.Direction} by {finding.Delta} between {finding.PreviousObservedAtUtc} and {finding.ObservedAtUtc}.",
                now);
            await notificationDispatcher.DispatchAsync(alert, now, cancellationToken).ConfigureAwait(false);
        }

        return finding;
    }
}
