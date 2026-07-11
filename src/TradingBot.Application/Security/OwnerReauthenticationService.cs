using System.Threading;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;

namespace TradingBot.Application.Security;

/// <summary>
/// Manages the lifecycle of owner re-authentication challenges: requesting a challenge for a
/// dangerous action, verifying a supplied credential against <see cref="IOwnerCredentialVerifier"/>,
/// and answering "does this subject currently hold a valid grant for this permission" for
/// <see cref="AuthorizationService"/>. Challenge state is in-memory only in this stage — durable
/// persistence is stage 06.
/// </summary>
public sealed class OwnerReauthenticationService(IOwnerCredentialVerifier verifier)
{
    private static readonly TimeSpan PendingWindow = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan GrantDuration = TimeSpan.FromMinutes(5);

    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, OwnerReauthenticationChallenge> _challenges = [];

    public OwnerReauthenticationChallenge RequestChallenge(UserIdentity subject, Permission forPermission, Instant occurredAtUtc)
    {
        OwnerReauthenticationChallenge challenge = OwnerReauthenticationChallenge.Request(
            subject, forPermission, occurredAtUtc, PendingWindow);

        lock (_lock)
        {
            _challenges[challenge.Id] = challenge;
        }

        return challenge;
    }

    /// <summary>
    /// Verifies <paramref name="suppliedSecret"/> against the challenge's subject via
    /// <see cref="IOwnerCredentialVerifier"/>. Returns <see langword="true"/> on success. The
    /// caller is responsible for clearing <paramref name="suppliedSecret"/>'s backing buffer
    /// after this returns; this method never logs or stores it.
    /// </summary>
    public async Task<bool> VerifyChallengeAsync(
        Guid challengeId,
        ReadOnlyMemory<char> suppliedSecret,
        Instant occurredAtUtc,
        CancellationToken cancellationToken)
    {
        OwnerReauthenticationChallenge challenge = GetChallenge(challengeId);

        bool verified = await verifier.VerifyAsync(challenge.Subject, suppliedSecret, cancellationToken).ConfigureAwait(false);

        lock (_lock)
        {
            if (verified)
            {
                challenge.RecordSuccessfulVerification(occurredAtUtc, GrantDuration);
            }
            else
            {
                challenge.RecordFailedAttempt(occurredAtUtc);
            }
        }

        return verified;
    }

    /// <summary>Whether <paramref name="subject"/> currently holds a valid, unexpired
    /// re-authentication grant for <paramref name="permission"/>.</summary>
    public bool HasValidGrant(UserIdentity subject, Permission permission, Instant nowUtc)
    {
        lock (_lock)
        {
            return _challenges.Values.Any(c =>
                c.Subject.SubjectId == subject.SubjectId &&
                c.ForPermission == permission &&
                c.IsGrantCurrentlyValid(nowUtc));
        }
    }

    public OwnerReauthenticationChallenge GetChallenge(Guid challengeId)
    {
        lock (_lock)
        {
            return _challenges.TryGetValue(challengeId, out OwnerReauthenticationChallenge? challenge)
                ? challenge
                : throw new KeyNotFoundException($"No re-authentication challenge with id {challengeId} exists.");
        }
    }
}
