using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Security;

/// <summary>
/// The immutable outcome of one authorization check — a point-in-time snapshot, not a
/// lifecycle entity, mirroring <c>TradingBot.Domain.Risk.RiskDecision</c> from stage 02: a new
/// check always produces a new decision rather than mutating a prior one.
/// </summary>
public sealed record AuthorizationDecision
{
    private AuthorizationDecision(
        UserIdentity subject,
        Permission permission,
        bool isGranted,
        string reason,
        Instant decidedAtUtc)
    {
        Subject = subject;
        Permission = permission;
        IsGranted = isGranted;
        Reason = reason;
        DecidedAtUtc = decidedAtUtc;
    }

    public UserIdentity Subject { get; }

    public Permission Permission { get; }

    public bool IsGranted { get; }

    public string Reason { get; }

    public Instant DecidedAtUtc { get; }

    public static AuthorizationDecision Grant(UserIdentity subject, Permission permission, string reason, Instant decidedAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(reason, nameof(reason));
        return new AuthorizationDecision(subject, permission, isGranted: true, reason, decidedAtUtc);
    }

    public static AuthorizationDecision Deny(UserIdentity subject, Permission permission, string reason, Instant decidedAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(reason, nameof(reason));
        return new AuthorizationDecision(subject, permission, isGranted: false, reason, decidedAtUtc);
    }
}
