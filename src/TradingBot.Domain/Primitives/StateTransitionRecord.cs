namespace TradingBot.Domain.Primitives;

/// <summary>
/// An immutable record of one state transition. <see cref="StateMachineEntity{TState}"/>
/// accumulates these in an append-only history so every important state transition is
/// traceable, per docs_governance/03_Architecture_Principles.md ("append-only audit") and the
/// master prompt's "every important state transition must be audited" rule. Persisting this
/// history to the durable audit log is the Persistence layer's responsibility (stage 06).
/// </summary>
public sealed record StateTransitionRecord<TState>(
    TState FromState,
    TState ToState,
    Instant OccurredAtUtc,
    string? Reason)
    where TState : struct, Enum;
