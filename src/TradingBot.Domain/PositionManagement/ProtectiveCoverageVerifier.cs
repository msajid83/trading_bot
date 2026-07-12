using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;

namespace TradingBot.Domain.PositionManagement;

/// <summary>
/// Verifies that every open position actually has an active protective stop — the "protective
/// coverage verification" stage 26's objective names. A position can lack coverage for several
/// reasons this check does not distinguish (its <see cref="ProtectiveExitPlan"/> never set a
/// stop, its tracker was never created at all, or a bug elsewhere released a stop without
/// replacing it) because from a safety standpoint they are all the same fact: capital is exposed
/// with nothing protecting it. <see cref="SafetyTrigger.MissingProtectiveOrder"/> already existed
/// for exactly this purpose since stage 2; <see cref="VerifyAndEnforce"/> is the first stage to
/// actually raise it, mirroring stage 24's <c>CircuitBreakers.CircuitBreakerEngine</c> precedent
/// of driving <see cref="SafetyStateMachine"/> directly, guarded the same way (<c>CanTransitionTo</c>)
/// so an already-Halted/EmergencyStopped machine is never re-triggered.
/// </summary>
public static class ProtectiveCoverageVerifier
{
    public static IReadOnlyList<PositionId> FindUncoveredPositions(
        IReadOnlyList<Position> openPositions, IReadOnlyDictionary<PositionId, ProtectiveExitTracker> trackers)
    {
        Guard.AgainstNull(openPositions, nameof(openPositions));
        Guard.AgainstNull(trackers, nameof(trackers));

        return
        [
            .. openPositions
                .Where(p => !trackers.TryGetValue(p.Id, out ProtectiveExitTracker? tracker) || !tracker.HasActiveProtection)
                .Select(p => p.Id),
        ];
    }

    /// <summary>
    /// Runs <see cref="FindUncoveredPositions"/> and, if any position lacks coverage and
    /// <paramref name="safetyMachine"/> is supplied, halts it. Returns <see langword="true"/> when
    /// every open position is covered.
    /// </summary>
    public static bool VerifyAndEnforce(
        IReadOnlyList<Position> openPositions,
        IReadOnlyDictionary<PositionId, ProtectiveExitTracker> trackers,
        SafetyStateMachine? safetyMachine,
        Instant nowUtc)
    {
        IReadOnlyList<PositionId> uncovered = FindUncoveredPositions(openPositions, trackers);

        if (uncovered.Count == 0)
        {
            return true;
        }

        if (safetyMachine is { } machine && machine.CanTransitionTo(SafetyState.Halted))
        {
            machine.Halt(SafetyTrigger.MissingProtectiveOrder, nowUtc);
        }

        return false;
    }
}
