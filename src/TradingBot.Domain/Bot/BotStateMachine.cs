using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Bot;

/// <summary>
/// Tracks the trading service process's own lifecycle. Deliberately separate from
/// <see cref="Safety.SafetyStateMachine"/>: this machine answers "is the process up and which
/// mode is it in", while the safety machine answers "is it currently safe to trade". A single
/// running process (<see cref="BotOperationalState.Running"/>) can still have its trading
/// safety posture halted independently.
/// </summary>
public sealed class BotStateMachine : StateMachineEntity<BotOperationalState>
{
    private static readonly IReadOnlyDictionary<BotOperationalState, IReadOnlySet<BotOperationalState>> Transitions =
        new Dictionary<BotOperationalState, IReadOnlySet<BotOperationalState>>
        {
            [BotOperationalState.Initializing] = new HashSet<BotOperationalState>
            {
                BotOperationalState.Running,
                BotOperationalState.Stopped,
            },
            [BotOperationalState.Running] = new HashSet<BotOperationalState>
            {
                BotOperationalState.Paused,
                BotOperationalState.Halted,
                BotOperationalState.EmergencyStopped,
                BotOperationalState.ShuttingDown,
            },
            [BotOperationalState.Paused] = new HashSet<BotOperationalState>
            {
                BotOperationalState.Running,
                BotOperationalState.EmergencyStopped,
                BotOperationalState.ShuttingDown,
            },
            [BotOperationalState.Halted] = new HashSet<BotOperationalState>
            {
                BotOperationalState.Running,
                BotOperationalState.EmergencyStopped,
                BotOperationalState.ShuttingDown,
            },
            [BotOperationalState.EmergencyStopped] = new HashSet<BotOperationalState>
            {
                // The only way out of an emergency stop is a full shutdown; resuming trading
                // requires a fresh process start, not an in-place state transition.
                BotOperationalState.ShuttingDown,
            },
            [BotOperationalState.ShuttingDown] = new HashSet<BotOperationalState>
            {
                BotOperationalState.Stopped,
            },
        };

    private BotStateMachine(Instant createdAtUtc)
        : base(BotOperationalState.Initializing, Transitions)
    {
        CreatedAtUtc = createdAtUtc;
    }

    public Instant CreatedAtUtc { get; }

    public static BotStateMachine CreateInitializing(Instant createdAtUtc) => new(createdAtUtc);

    public void MarkRunning(Instant occurredAtUtc) =>
        TransitionTo(BotOperationalState.Running, occurredAtUtc, "Startup complete.");

    public void MarkInitializationFailed(Instant occurredAtUtc, string reason) =>
        TransitionTo(BotOperationalState.Stopped, occurredAtUtc, reason);

    public void Pause(Instant occurredAtUtc, string reason) =>
        TransitionTo(BotOperationalState.Paused, occurredAtUtc, reason);

    public void Resume(Instant occurredAtUtc) =>
        TransitionTo(BotOperationalState.Running, occurredAtUtc, "Resumed.");

    public void Halt(Instant occurredAtUtc, string reason) =>
        TransitionTo(BotOperationalState.Halted, occurredAtUtc, reason);

    public void EmergencyStop(Instant occurredAtUtc, string reason) =>
        TransitionTo(BotOperationalState.EmergencyStopped, occurredAtUtc, reason);

    public void BeginShutdown(Instant occurredAtUtc, string reason) =>
        TransitionTo(BotOperationalState.ShuttingDown, occurredAtUtc, reason);

    public void MarkStopped(Instant occurredAtUtc) =>
        TransitionTo(BotOperationalState.Stopped, occurredAtUtc, "Shutdown complete.");
}
