using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;

namespace TradingBot.Domain.Tests.Security;

public sealed class OwnerReauthenticationChallengeTests
{
    private static Instant At(int minute) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, minute, 0, TimeSpan.Zero));

    private static readonly UserIdentity Owner = UserIdentity.Create("S-1-5-21-owner", "Jane", Role.Owner);
    private static readonly UserIdentity NonOwner = UserIdentity.Create("S-1-5-21-op", "John", Role.Operator);

    [Fact]
    public void Request_ForNonOwnerSubject_Throws()
    {
        Action act = () => OwnerReauthenticationChallenge.Request(
            NonOwner, Permission.ManageApiCredentials, At(0), TimeSpan.FromMinutes(2));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Request_ForNonDangerousPermission_Throws()
    {
        Action act = () => OwnerReauthenticationChallenge.Request(
            Owner, Permission.ViewDashboard, At(0), TimeSpan.FromMinutes(2));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Request_StartsInPendingState()
    {
        OwnerReauthenticationChallenge challenge = OwnerReauthenticationChallenge.Request(
            Owner, Permission.ManageApiCredentials, At(0), TimeSpan.FromMinutes(2));

        challenge.State.Should().Be(OwnerReauthenticationState.Pending);
        challenge.FailedAttemptCount.Should().Be(0);
    }

    [Fact]
    public void RecordSuccessfulVerification_TransitionsToVerifiedWithGrantWindow()
    {
        OwnerReauthenticationChallenge challenge = OwnerReauthenticationChallenge.Request(
            Owner, Permission.ManageApiCredentials, At(0), TimeSpan.FromMinutes(2));

        challenge.RecordSuccessfulVerification(At(1), TimeSpan.FromMinutes(5));

        challenge.State.Should().Be(OwnerReauthenticationState.Verified);
        challenge.IsGrantCurrentlyValid(At(3)).Should().BeTrue();
        challenge.IsGrantCurrentlyValid(At(7)).Should().BeFalse();
    }

    [Fact]
    public void RecordFailedAttempt_BelowThreshold_StaysPending()
    {
        OwnerReauthenticationChallenge challenge = OwnerReauthenticationChallenge.Request(
            Owner, Permission.ManageApiCredentials, At(0), TimeSpan.FromMinutes(2));

        for (int i = 0; i < OwnerReauthenticationChallenge.MaxFailedAttempts - 1; i++)
        {
            challenge.RecordFailedAttempt(At(0));
        }

        challenge.State.Should().Be(OwnerReauthenticationState.Pending);
        challenge.FailedAttemptCount.Should().Be(OwnerReauthenticationChallenge.MaxFailedAttempts - 1);
    }

    [Fact]
    public void RecordFailedAttempt_AtThreshold_LocksOutToFailed()
    {
        // Authentication throttling: repeated wrong entries must lock the challenge, not allow
        // unlimited retries.
        OwnerReauthenticationChallenge challenge = OwnerReauthenticationChallenge.Request(
            Owner, Permission.ManageApiCredentials, At(0), TimeSpan.FromMinutes(2));

        for (int i = 0; i < OwnerReauthenticationChallenge.MaxFailedAttempts; i++)
        {
            challenge.RecordFailedAttempt(At(0));
        }

        challenge.State.Should().Be(OwnerReauthenticationState.Failed);
    }

    [Fact]
    public void RecordSuccessfulVerification_AfterFailed_Throws()
    {
        OwnerReauthenticationChallenge challenge = OwnerReauthenticationChallenge.Request(
            Owner, Permission.ManageApiCredentials, At(0), TimeSpan.FromMinutes(2));

        for (int i = 0; i < OwnerReauthenticationChallenge.MaxFailedAttempts; i++)
        {
            challenge.RecordFailedAttempt(At(0));
        }

        Action act = () => challenge.RecordSuccessfulVerification(At(1), TimeSpan.FromMinutes(5));

        act.Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void Expire_BeforePendingDeadline_Throws()
    {
        OwnerReauthenticationChallenge challenge = OwnerReauthenticationChallenge.Request(
            Owner, Permission.ManageApiCredentials, At(0), TimeSpan.FromMinutes(2));

        Action act = () => challenge.Expire(At(1));

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Expire_AfterPendingDeadline_Succeeds()
    {
        OwnerReauthenticationChallenge challenge = OwnerReauthenticationChallenge.Request(
            Owner, Permission.ManageApiCredentials, At(0), TimeSpan.FromMinutes(2));

        challenge.Expire(At(2));

        challenge.State.Should().Be(OwnerReauthenticationState.Expired);
    }

    [Fact]
    public void Expire_AfterGrantWindow_SucceedsFromVerified()
    {
        OwnerReauthenticationChallenge challenge = OwnerReauthenticationChallenge.Request(
            Owner, Permission.ManageApiCredentials, At(0), TimeSpan.FromMinutes(2));
        challenge.RecordSuccessfulVerification(At(1), TimeSpan.FromMinutes(5));

        challenge.Expire(At(6));

        challenge.State.Should().Be(OwnerReauthenticationState.Expired);
    }

    [Fact]
    public void IsGrantCurrentlyValid_WhenNeverVerified_IsFalse()
    {
        OwnerReauthenticationChallenge challenge = OwnerReauthenticationChallenge.Request(
            Owner, Permission.ManageApiCredentials, At(0), TimeSpan.FromMinutes(2));

        challenge.IsGrantCurrentlyValid(At(0)).Should().BeFalse();
    }
}
