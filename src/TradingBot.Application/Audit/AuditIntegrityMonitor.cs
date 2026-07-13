using TradingBot.Application.Notifications;
using TradingBot.Application.Persistence;
using TradingBot.Domain.Alerts;
using TradingBot.Domain.Audit;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Audit;

/// <summary>
/// The anti-tamper policy this stage's objective names: on demand (and, via
/// <c>Service.AuditIntegrityMonitorHostedService</c>, on a timer), walks the durable audit chain
/// via <see cref="IAuditLogRepository.VerifyChainIntegrityAsync"/> — a mechanism that has existed
/// since stage 07 with no caller until now, the same "wire up an already-built service" pattern
/// stages 31/33/34 each already applied to a different pre-existing mechanism — and raises a
/// <see cref="AlertSeverity.Critical"/> <see cref="AlertCategory.System"/> alert through
/// <see cref="NotificationDispatcher"/> if any entry fails to verify. A break here means the
/// stored audit log itself was altered outside the application, the single most serious integrity
/// failure this platform can detect about its own historical record.
/// </summary>
public sealed class AuditIntegrityMonitor(IAuditLogRepository auditLogRepository, NotificationDispatcher notificationDispatcher)
{
    public async Task<AuditChainVerification> CheckAsync(Instant now, CancellationToken cancellationToken)
    {
        AuditChainVerification verification = await auditLogRepository
            .VerifyChainIntegrityAsync(cancellationToken)
            .ConfigureAwait(false);

        if (!verification.IsValid)
        {
            Alert alert = Alert.Create(
                AlertSeverity.Critical, AlertCategory.System, dedupeKey: "AuditChainTampered",
                title: "Audit log integrity check failed",
                message: $"Audit chain verification failed at sequence {verification.FirstInvalidSequenceNumber}: {verification.Reason}",
                now);
            await notificationDispatcher.DispatchAsync(alert, now, cancellationToken).ConfigureAwait(false);
        }

        return verification;
    }
}
