using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Security;

/// <summary>
/// An authenticated subject: a stable identifier (typically a Windows SID, but kept as an
/// opaque validated string so the domain doesn't need to know about
/// <see cref="System.Security.Principal.SecurityIdentifier"/>), a display name, and the
/// subject's currently assigned <see cref="Security.Role"/>.
/// </summary>
public sealed record UserIdentity
{
    private UserIdentity(string subjectId, string displayName, Role role)
    {
        SubjectId = subjectId;
        DisplayName = displayName;
        Role = role;
    }

    /// <summary>Stable identifier for the subject (e.g. a Windows SID string). Used for
    /// equality/lookup; never a secret.</summary>
    public string SubjectId { get; }

    public string DisplayName { get; }

    public Role Role { get; }

    public static UserIdentity Create(string subjectId, string displayName, Role role)
    {
        Guard.AgainstNullOrWhiteSpace(subjectId, nameof(subjectId));
        Guard.AgainstNullOrWhiteSpace(displayName, nameof(displayName));

        return new UserIdentity(subjectId, displayName, role);
    }

    /// <summary>Returns an identity with the same subject/display name but a different role —
    /// used when re-resolving a subject's current role assignment without discarding who they
    /// are.</summary>
    public UserIdentity WithRole(Role role) => new(SubjectId, DisplayName, role);
}
