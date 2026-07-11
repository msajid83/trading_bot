namespace TradingBot.Domain.Primitives;

/// <summary>
/// Thrown when code attempts to move a <see cref="StateMachineEntity{TState}"/> to a state
/// that is not reachable from its current state. Every state machine in the domain declares
/// its allowed transitions explicitly (docs_governance/03_Architecture_Principles.md: "explicit
/// state machines"), so this exception indicates a caller bug, not a data problem.
/// </summary>
public sealed class InvalidStateTransitionException : DomainException
{
    public InvalidStateTransitionException(string entityName, string fromState, string toState)
        : base($"{entityName} cannot transition from '{fromState}' to '{toState}'.")
    {
        EntityName = entityName;
        FromState = fromState;
        ToState = toState;
    }

    public string EntityName { get; }

    public string FromState { get; }

    public string ToState { get; }
}
