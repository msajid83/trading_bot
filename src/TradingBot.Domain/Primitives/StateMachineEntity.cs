using System.Threading;

namespace TradingBot.Domain.Primitives;

/// <summary>
/// Base class for domain entities whose lifecycle is an explicit state machine (bot state,
/// signals, trade intents, orders, positions, safety state). A subtype declares its own
/// allowed-transitions table and calls <see cref="TransitionTo"/> from its own domain methods
/// (e.g. <c>Order.Accept(...)</c>, <c>Order.Cancel(...)</c>); this base class only supplies the
/// shared mechanics: validating the transition is allowed, recording it in an append-only
/// history, and making the mutation atomic under concurrent access.
/// </summary>
/// <remarks>
/// Transitions are serialized with a private lock because multiple asynchronous paths can race
/// to mutate the same entity (e.g. an exchange fill event and a user-initiated cancel arriving
/// concurrently for the same <c>Order</c>). This directly supports the Test Strategy invariant
/// "no unsafe balance race".
/// </remarks>
public abstract class StateMachineEntity<TState>
    where TState : struct, Enum
{
    private readonly Lock _transitionLock = new();
    private readonly IReadOnlyDictionary<TState, IReadOnlySet<TState>> _allowedTransitions;
    private readonly List<StateTransitionRecord<TState>> _history = [];

    protected StateMachineEntity(
        TState initialState,
        IReadOnlyDictionary<TState, IReadOnlySet<TState>> allowedTransitions)
    {
        State = initialState;
        _allowedTransitions = Guard.AgainstNull(allowedTransitions, nameof(allowedTransitions));
    }

    public TState State { get; private set; }

    /// <summary>Append-only record of every transition this entity has undergone.</summary>
    public IReadOnlyList<StateTransitionRecord<TState>> History
    {
        get
        {
            lock (_transitionLock)
            {
                return _history.ToArray();
            }
        }
    }

    public bool CanTransitionTo(TState nextState) =>
        _allowedTransitions.TryGetValue(State, out IReadOnlySet<TState>? allowed) && allowed.Contains(nextState);

    /// <summary>
    /// Moves the entity to <paramref name="nextState"/> if, and only if, that transition is
    /// declared legal from the current state. Throws <see cref="InvalidStateTransitionException"/>
    /// otherwise — this is the fail-closed behavior required for every safety-relevant state
    /// machine in this system.
    /// </summary>
    protected void TransitionTo(TState nextState, Instant occurredAtUtc, string? reason = null)
    {
        lock (_transitionLock)
        {
            if (!_allowedTransitions.TryGetValue(State, out IReadOnlySet<TState>? allowed) || !allowed.Contains(nextState))
            {
                throw new InvalidStateTransitionException(GetType().Name, State.ToString(), nextState.ToString());
            }

            _history.Add(new StateTransitionRecord<TState>(State, nextState, occurredAtUtc, reason));
            State = nextState;
        }
    }
}
