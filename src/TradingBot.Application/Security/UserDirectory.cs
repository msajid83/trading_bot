using System.Threading;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;

namespace TradingBot.Application.Security;

/// <summary>
/// In-memory directory mapping a subject id (typically a Windows SID) to their assigned
/// <see cref="Role"/>, with an append-only audit trail of every assignment change. Durable
/// persistence is stage 06. An unknown subject resolves to no role at all rather than a
/// default — an unrecognized Windows account must be explicitly onboarded by an Owner
/// (<see cref="Permission.ManageUserRoles"/>), never silently treated as a Viewer or anything
/// else; this is the fail-closed behavior the master prompt requires for unrecognized state.
/// </summary>
public sealed class UserDirectory
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Role> _assignments = [];
    private readonly List<UserRoleAssignmentRecord> _history = [];

    public Role? Resolve(string subjectId)
    {
        lock (_lock)
        {
            return _assignments.TryGetValue(subjectId, out Role role) ? role : null;
        }
    }

    public IReadOnlyList<UserRoleAssignmentRecord> History
    {
        get
        {
            lock (_lock)
            {
                return _history.ToArray();
            }
        }
    }

    public UserRoleAssignmentRecord Assign(
        string subjectId,
        Role newRole,
        string changedBySubjectId,
        string reason,
        Instant occurredAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(subjectId, nameof(subjectId));

        lock (_lock)
        {
            Role? previousRole = _assignments.TryGetValue(subjectId, out Role existing) ? existing : null;
            UserRoleAssignmentRecord record = UserRoleAssignmentRecord.Create(
                subjectId, newRole, previousRole, changedBySubjectId, reason, occurredAtUtc);

            _assignments[subjectId] = newRole;
            _history.Add(record);
            return record;
        }
    }
}
