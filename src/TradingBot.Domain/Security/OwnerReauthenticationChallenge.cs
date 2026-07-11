using System.Threading;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Security;

/// <summary>
/// A single owner re-authentication challenge raised before a dangerous action
/// (<see cref="RolePermissions.DangerousActions"/>) is allowed to proceed. Verifying the
/// challenge does not perform any cryptographic or OS-level check itself — that is the
/// Application/Infrastructure layer's job (<c>IOwnerCredentialVerifier</c>); this type only
/// tracks the challenge's lifecycle, attempt count, and grant expiry.
/// </summary>
public sealed class OwnerReauthenticationChallenge : StateMachineEntity<OwnerReauthenticationState>
{
    /// <summary>Failed attempts allowed before the challenge locks out and a brand-new
    /// challenge must be requested — authentication throttling.</summary>
    public const int MaxFailedAttempts = 5;

    // Guards RecordFailedAttempt's increment-then-maybe-transition as one critical section —
    // the same reasoning as TradingBot.Domain.Orders.Order._fillLock (ADR 0003): without this,
    // concurrent failed attempts could each read a stale FailedAttemptCount, or a call arriving
    // after lockout could throw InvalidStateTransitionException instead of being a safe no-op.
    private readonly Lock _attemptLock = new();

    private static readonly IReadOnlyDictionary<OwnerReauthenticationState, IReadOnlySet<OwnerReauthenticationState>> Transitions =
        new Dictionary<OwnerReauthenticationState, IReadOnlySet<OwnerReauthenticationState>>
        {
            [OwnerReauthenticationState.Pending] = new HashSet<OwnerReauthenticationState>
            {
                OwnerReauthenticationState.Verified,
                OwnerReauthenticationState.Failed,
                OwnerReauthenticationState.Expired,
            },
            [OwnerReauthenticationState.Verified] = new HashSet<OwnerReauthenticationState>
            {
                OwnerReauthenticationState.Expired,
            },
        };

    private OwnerReauthenticationChallenge(
        Guid id,
        UserIdentity subject,
        Permission forPermission,
        Instant requestedAtUtc,
        Instant pendingExpiresAtUtc)
        : base(OwnerReauthenticationState.Pending, Transitions)
    {
        Id = id;
        Subject = subject;
        ForPermission = forPermission;
        RequestedAtUtc = requestedAtUtc;
        PendingExpiresAtUtc = pendingExpiresAtUtc;
        FailedAttemptCount = 0;
    }

    public Guid Id { get; }

    public UserIdentity Subject { get; }

    /// <summary>The dangerous action this challenge was raised to authorize.</summary>
    public Permission ForPermission { get; }

    public Instant RequestedAtUtc { get; }

    /// <summary>The challenge auto-expires if not verified by this time.</summary>
    public Instant PendingExpiresAtUtc { get; }

    public Instant? VerifiedAtUtc { get; private set; }

    /// <summary>Once verified, the grant this challenge represents is valid until this time.</summary>
    public Instant? GrantExpiresAtUtc { get; private set; }

    public int FailedAttemptCount { get; private set; }

    public static OwnerReauthenticationChallenge Request(
        UserIdentity subject,
        Permission forPermission,
        Instant requestedAtUtc,
        TimeSpan pendingWindow)
    {
        if (subject.Role != Role.Owner)
        {
            throw new ArgumentException(
                $"Only an Owner may be challenged for re-authentication; subject has role {subject.Role}.",
                nameof(subject));
        }

        if (!RolePermissions.IsDangerous(forPermission))
        {
            throw new ArgumentException(
                $"{forPermission} is not a dangerous action and does not require re-authentication.",
                nameof(forPermission));
        }

        Instant pendingExpiresAtUtc = Instant.FromUtc(requestedAtUtc.Value + pendingWindow);

        return new OwnerReauthenticationChallenge(Guid.NewGuid(), subject, forPermission, requestedAtUtc, pendingExpiresAtUtc);
    }

    /// <summary>Records a correct credential re-entry, opening a time-boxed grant.</summary>
    public void RecordSuccessfulVerification(Instant occurredAtUtc, TimeSpan grantDuration)
    {
        lock (_attemptLock)
        {
            TransitionTo(OwnerReauthenticationState.Verified, occurredAtUtc, "Owner credential re-verified.");
            VerifiedAtUtc = occurredAtUtc;
            GrantExpiresAtUtc = Instant.FromUtc(occurredAtUtc.Value + grantDuration);
        }
    }

    /// <summary>
    /// Records an incorrect credential re-entry. Stays <see cref="OwnerReauthenticationState.Pending"/>
    /// while attempts remain; transitions to <see cref="OwnerReauthenticationState.Failed"/> once
    /// <see cref="MaxFailedAttempts"/> is reached — the caller must request a new challenge after
    /// that, not retry this one. The count keeps incrementing even after lockout (useful for
    /// spotting a brute-force burst), but the state transition is only attempted once, so a late
    /// or concurrent call arriving after lockout is a safe no-op rather than an exception.
    /// </summary>
    public void RecordFailedAttempt(Instant occurredAtUtc)
    {
        lock (_attemptLock)
        {
            FailedAttemptCount++;

            if (FailedAttemptCount >= MaxFailedAttempts && State == OwnerReauthenticationState.Pending)
            {
                TransitionTo(OwnerReauthenticationState.Failed, occurredAtUtc, $"{FailedAttemptCount} failed attempts; challenge locked out.");
            }
        }
    }

    public void Expire(Instant occurredAtUtc)
    {
        Instant relevantDeadline = State == OwnerReauthenticationState.Verified && GrantExpiresAtUtc is { } grantExpiry
            ? grantExpiry
            : PendingExpiresAtUtc;

        if (occurredAtUtc < relevantDeadline)
        {
            throw new InvalidOperationException("Challenge has not reached its expiry time yet.");
        }

        TransitionTo(OwnerReauthenticationState.Expired, occurredAtUtc, "Challenge or grant expired.");
    }

    public bool IsGrantCurrentlyValid(Instant nowUtc) =>
        State == OwnerReauthenticationState.Verified && GrantExpiresAtUtc is { } expiry && nowUtc <= expiry;
}
