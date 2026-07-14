using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;

namespace TradingBot.Application.Security;

/// <summary>
/// The "automatic revocation" this stage's objective names: watches <see cref="SafetyStateMachine"/>
/// and, whenever it is <see cref="SafetyState.Halted"/> or <see cref="SafetyState.EmergencyStopped"/>
/// while this machine currently holds a live-trading unlock, immediately revokes it through
/// <see cref="LiveTradingUnlockService.RevokeAsync"/> — no circuit breaker trip or emergency stop
/// should ever leave live-trading authority standing. This is deliberately a periodic poll (the
/// same shape <c>Diagnostics.ClockJumpMonitor</c>/<c>Audit.AuditIntegrityMonitor</c> already use)
/// rather than a direct subscription, since <c>CircuitBreakers.CircuitBreakerEngine</c> and
/// <c>SafetyStateMachine</c> are pure Domain types with no event/callback mechanism of their own.
/// </summary>
public sealed class LiveTradingAutoRevocationMonitor(
    SafetyStateMachine safetyStateMachine, IMachineIdentityProvider machineIdentityProvider, LiveTradingUnlockService unlockService)
{
    public async Task<bool> CheckAsync(Instant now, CancellationToken cancellationToken)
    {
        string machineId = machineIdentityProvider.GetMachineId();

        if (!unlockService.IsCurrentlyUnlocked(machineId, now))
        {
            return false;
        }

        if (safetyStateMachine.State is not (SafetyState.Halted or SafetyState.EmergencyStopped))
        {
            return false;
        }

        await unlockService
            .RevokeAsync($"Automatic revocation: safety state is {safetyStateMachine.State}.", now, cancellationToken)
            .ConfigureAwait(false);

        return true;
    }
}
