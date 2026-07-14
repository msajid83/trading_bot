using TradingBot.Application.Configuration;
using TradingBot.Application.Notifications;
using TradingBot.Domain.Alerts;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Security;

/// <summary>
/// The single entry point for granting or revoking live-trading authority. Deliberately holds no
/// <see cref="AuthorizationService"/> dependency of its own — authorization is checked exactly
/// once, by <c>Service.IpcLiveGatingHostedService</c> before this class is ever called, the same
/// separation <c>TradeControl.TradeControlService</c> already established (that class has no
/// <see cref="AuthorizationService"/> dependency either). Every successful issuance immediately
/// clamps <see cref="PolicyEngine"/> to the mandated manual micro-size phase — an operator never
/// gets full-size live trading the moment an unlock is issued; escalating past micro-size is a
/// deliberately separate action (<see cref="GraduateFromMicroSize"/>).
/// </summary>
public sealed class LiveTradingUnlockService(
    MachineBoundUnlockRegistry registry, PolicyEngine policyEngine, NotificationDispatcher notificationDispatcher)
{
    /// <summary>A deliberately tiny cap — a handful of dollars of notional per order — so a
    /// mistake during the very first live trades this unlock authorizes cannot lose more than a
    /// trivial amount before an operator explicitly graduates out of this phase.</summary>
    public static readonly Percentage MicroSizeRiskPerTradePercent = Percentage.FromPercent(0.1m);

    public const decimal MicroSizeMaxOrderNotional = 10m;

    public MachineBoundUnlock? Current => registry.Current;

    /// <summary>Caller (<c>Service.IpcLiveGatingHostedService</c>) must already have authorized
    /// <paramref name="subject"/> for <c>Domain.Security.Permission.ActivateLiveMode</c> before
    /// calling this.</summary>
    public MachineBoundUnlock RequestUnlock(UserIdentity subject, string machineId, TimeSpan duration, string reason, Instant now)
    {
        MachineBoundUnlock unlock = registry.Issue(machineId, subject, duration, reason, now);

        policyEngine.ApplyUserOverride(
            new PolicyOverride { RiskPerTradePercent = MicroSizeRiskPerTradePercent, MaxOrderNotional = MicroSizeMaxOrderNotional },
            subject.DisplayName, "Manual micro-size phase applied automatically at live-trading unlock.", now);

        return unlock;
    }

    /// <summary>Escalates the currently-unlocked machine past the micro-size phase to
    /// <paramref name="riskPerTradePercent"/>/<paramref name="maxOrderNotional"/> — a deliberate,
    /// separate operator action, never automatic.</summary>
    public void GraduateFromMicroSize(
        UserIdentity subject, string machineId, Percentage riskPerTradePercent, decimal maxOrderNotional, string reason, Instant now)
    {
        if (!registry.IsCurrentlyUnlocked(machineId, now))
        {
            throw new InvalidOperationException("This machine does not currently hold a valid live-trading unlock.");
        }

        policyEngine.ApplyUserOverride(
            new PolicyOverride { RiskPerTradePercent = riskPerTradePercent, MaxOrderNotional = maxOrderNotional },
            subject.DisplayName, reason, now);
    }

    public async Task RevokeAsync(string reason, Instant now, CancellationToken cancellationToken)
    {
        registry.Revoke(reason, now);

        policyEngine.ApplyUserOverride(
            new PolicyOverride { LiveTradingEnabled = false }, "system:live-trading-unlock", reason, now);

        Alert alert = Alert.Create(
            AlertSeverity.Critical, AlertCategory.TradeControl, dedupeKey: "LiveTradingUnlockRevoked",
            title: "Live trading unlock revoked", message: reason, now);
        await notificationDispatcher.DispatchAsync(alert, now, cancellationToken).ConfigureAwait(false);
    }

    public bool IsCurrentlyUnlocked(string machineId, Instant now) => registry.IsCurrentlyUnlocked(machineId, now);
}
