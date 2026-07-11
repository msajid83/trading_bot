using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Safety;

/// <summary>
/// Tracks the system-wide trading safety posture. One instance exists per running service.
/// <see cref="SafetyState.EmergencyStopped"/> is reachable directly from every other state —
/// an emergency stop must never be blocked by whatever state the system happens to be in — and
/// once there, the only way out is <see cref="SafetyState.Recovering"/>, which requires an
/// explicit operator action (never automatic), per the "fail closed" and "capital preservation"
/// principles in docs_governance/01_Product_Vision_and_PRD.md.
/// </summary>
public sealed class SafetyStateMachine : StateMachineEntity<SafetyState>
{
    private static readonly IReadOnlyDictionary<SafetyState, IReadOnlySet<SafetyState>> Transitions =
        new Dictionary<SafetyState, IReadOnlySet<SafetyState>>
        {
            [SafetyState.Normal] = new HashSet<SafetyState>
            {
                SafetyState.Degraded,
                SafetyState.Halted,
                SafetyState.EmergencyStopped,
            },
            [SafetyState.Degraded] = new HashSet<SafetyState>
            {
                SafetyState.Normal,
                SafetyState.Halted,
                SafetyState.EmergencyStopped,
            },
            [SafetyState.Halted] = new HashSet<SafetyState>
            {
                SafetyState.Recovering,
                SafetyState.EmergencyStopped,
            },
            [SafetyState.Recovering] = new HashSet<SafetyState>
            {
                SafetyState.Normal,
                SafetyState.Halted,
                SafetyState.EmergencyStopped,
            },
            [SafetyState.EmergencyStopped] = new HashSet<SafetyState>
            {
                SafetyState.Recovering,
            },
        };

    private SafetyStateMachine(Instant createdAtUtc)
        : base(SafetyState.Normal, Transitions)
    {
        CreatedAtUtc = createdAtUtc;
    }

    public Instant CreatedAtUtc { get; }

    public static SafetyStateMachine CreateNormal(Instant createdAtUtc) => new(createdAtUtc);

    public void ReportDegraded(SafetyTrigger trigger, Instant occurredAtUtc) =>
        TransitionTo(SafetyState.Degraded, occurredAtUtc, $"Degraded: {trigger}.");

    public void Halt(SafetyTrigger trigger, Instant occurredAtUtc) =>
        TransitionTo(SafetyState.Halted, occurredAtUtc, $"Halted: {trigger}.");

    /// <summary>The hardest stop. Reachable from any state, including another emergency stop's
    /// aftermath, since a second, independent emergency trigger must never be swallowed.</summary>
    public void EmergencyStop(Instant occurredAtUtc, string reason) =>
        TransitionTo(SafetyState.EmergencyStopped, occurredAtUtc, reason);

    /// <summary>Begins recovery. Callers must gate this behind an explicit operator action —
    /// the domain layer has no notion of "automatic" recovery.</summary>
    public void BeginRecovery(Instant occurredAtUtc, string operatorNote) =>
        TransitionTo(SafetyState.Recovering, occurredAtUtc, operatorNote);

    public void ConfirmRecovered(Instant occurredAtUtc) =>
        TransitionTo(SafetyState.Normal, occurredAtUtc, "Recovery confirmed; resuming normal operation.");
}
