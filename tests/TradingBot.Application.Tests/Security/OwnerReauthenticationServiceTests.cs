using TradingBot.Application.Security;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;

namespace TradingBot.Application.Tests.Security;

public sealed class OwnerReauthenticationServiceTests
{
    private static Instant At(int minute) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, minute, 0, TimeSpan.Zero));

    private static readonly UserIdentity Owner = UserIdentity.Create("S-1-5-21-owner", "Jane", Role.Owner);

    [Fact]
    public async Task VerifyChallengeAsync_WithCorrectSecret_GrantsAccess()
    {
        var service = new OwnerReauthenticationService(new FakeOwnerCredentialVerifier(result: true));
        OwnerReauthenticationChallenge challenge = service.RequestChallenge(Owner, Permission.ManageApiCredentials, At(0));

        bool verified = await service.VerifyChallengeAsync(challenge.Id, "correct".AsMemory(), At(1), CancellationToken.None);

        verified.Should().BeTrue();
        service.HasValidGrant(Owner, Permission.ManageApiCredentials, At(1)).Should().BeTrue();
    }

    [Fact]
    public async Task VerifyChallengeAsync_WithIncorrectSecret_DoesNotGrantAccess()
    {
        var service = new OwnerReauthenticationService(new FakeOwnerCredentialVerifier(result: false));
        OwnerReauthenticationChallenge challenge = service.RequestChallenge(Owner, Permission.ManageApiCredentials, At(0));

        bool verified = await service.VerifyChallengeAsync(challenge.Id, "wrong".AsMemory(), At(1), CancellationToken.None);

        verified.Should().BeFalse();
        service.HasValidGrant(Owner, Permission.ManageApiCredentials, At(1)).Should().BeFalse();
    }

    [Fact]
    public void HasValidGrant_ForUnrelatedPermission_IsFalse()
    {
        var service = new OwnerReauthenticationService(new FakeOwnerCredentialVerifier(result: true));

        service.HasValidGrant(Owner, Permission.ChangeRiskSettings, At(0)).Should().BeFalse();
    }

    [Fact]
    public async Task HasValidGrant_AfterGrantExpires_IsFalse()
    {
        var service = new OwnerReauthenticationService(new FakeOwnerCredentialVerifier(result: true));
        OwnerReauthenticationChallenge challenge = service.RequestChallenge(Owner, Permission.ManageApiCredentials, At(0));
        await service.VerifyChallengeAsync(challenge.Id, "correct".AsMemory(), At(0), CancellationToken.None);

        service.HasValidGrant(Owner, Permission.ManageApiCredentials, At(0)).Should().BeTrue();
        service.HasValidGrant(Owner, Permission.ManageApiCredentials, At(30)).Should().BeFalse();
    }

    [Fact]
    public void GetChallenge_WithUnknownId_Throws()
    {
        var service = new OwnerReauthenticationService(new FakeOwnerCredentialVerifier(result: true));

        Action act = () => service.GetChallenge(Guid.NewGuid());

        act.Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    public async Task VerifyChallengeAsync_RepeatedFailures_EventuallyLockOut()
    {
        var service = new OwnerReauthenticationService(new FakeOwnerCredentialVerifier(result: false));
        OwnerReauthenticationChallenge challenge = service.RequestChallenge(Owner, Permission.ManageApiCredentials, At(0));

        for (int i = 0; i < OwnerReauthenticationChallenge.MaxFailedAttempts; i++)
        {
            await service.VerifyChallengeAsync(challenge.Id, "wrong".AsMemory(), At(0), CancellationToken.None);
        }

        service.GetChallenge(challenge.Id).State.Should().Be(OwnerReauthenticationState.Failed);
    }

    [Fact]
    public async Task ConcurrentVerifyAttempts_NeverExceedMaxFailedAttemptsBookkeeping()
    {
        var service = new OwnerReauthenticationService(new FakeOwnerCredentialVerifier(result: false));
        OwnerReauthenticationChallenge challenge = service.RequestChallenge(Owner, Permission.ManageApiCredentials, At(0));

        var tasks = Enumerable.Range(0, 20)
            .Select(_ => service.VerifyChallengeAsync(challenge.Id, "wrong".AsMemory(), At(0), CancellationToken.None));
        await Task.WhenAll(tasks);

        // Locked out after MaxFailedAttempts; further attempts beyond that must not corrupt the
        // counter or leave the challenge in an inconsistent state.
        OwnerReauthenticationChallenge final = service.GetChallenge(challenge.Id);
        final.State.Should().Be(OwnerReauthenticationState.Failed);
        final.FailedAttemptCount.Should().Be(20);
    }
}
