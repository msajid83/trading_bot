using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Security;

/// <summary>An append-only audit entry for a role assignment change — assigning or changing a
/// user's role is itself a dangerous action (<see cref="Permission.ManageUserRoles"/>) and must
/// be traceable.</summary>
public sealed record UserRoleAssignmentRecord
{
    private UserRoleAssignmentRecord(
        string subjectId,
        Role newRole,
        Role? previousRole,
        string changedBySubjectId,
        string reason,
        Instant occurredAtUtc)
    {
        SubjectId = subjectId;
        NewRole = newRole;
        PreviousRole = previousRole;
        ChangedBySubjectId = changedBySubjectId;
        Reason = reason;
        OccurredAtUtc = occurredAtUtc;
    }

    public string SubjectId { get; }

    public Role NewRole { get; }

    /// <summary><see langword="null"/> for a subject's first-ever role assignment.</summary>
    public Role? PreviousRole { get; }

    public string ChangedBySubjectId { get; }

    public string Reason { get; }

    public Instant OccurredAtUtc { get; }

    public static UserRoleAssignmentRecord Create(
        string subjectId,
        Role newRole,
        Role? previousRole,
        string changedBySubjectId,
        string reason,
        Instant occurredAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(subjectId, nameof(subjectId));
        Guard.AgainstNullOrWhiteSpace(changedBySubjectId, nameof(changedBySubjectId));
        Guard.AgainstNullOrWhiteSpace(reason, nameof(reason));

        return new UserRoleAssignmentRecord(subjectId, newRole, previousRole, changedBySubjectId, reason, occurredAtUtc);
    }
}
