using TradingBot.Application.Security;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;

namespace TradingBot.Application.Tests.Security;

public sealed class AuthorizationServiceTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static readonly UserIdentity Viewer = UserIdentity.Create("S-1-5-21-viewer", "Vic", Role.Viewer);
    private static readonly UserIdentity Owner = UserIdentity.Create("S-1-5-21-owner", "Jane", Role.Owner);

    [Fact]
    public void Authorize_RolePermitsAndNotDangerous_Grants()
    {
        var reauth = new OwnerReauthenticationService(new FakeOwnerCredentialVerifier(result: true));
        var sut = new AuthorizationService(reauth);

        AuthorizationDecision decision = sut.Authorize(Viewer, Permission.ViewDashboard, Now());

        decision.IsGranted.Should().BeTrue();
    }

    [Fact]
    public void Authorize_RoleDoesNotPermit_Denies()
    {
        var reauth = new OwnerReauthenticationService(new FakeOwnerCredentialVerifier(result: true));
        var sut = new AuthorizationService(reauth);

        AuthorizationDecision decision = sut.Authorize(Viewer, Permission.ManageApiCredentials, Now());

        decision.IsGranted.Should().BeFalse();
        decision.Reason.Should().Contain("Viewer");
    }

    [Fact]
    public void Authorize_OwnerWithoutReauthenticationGrant_DeniesDangerousAction()
    {
        var reauth = new OwnerReauthenticationService(new FakeOwnerCredentialVerifier(result: true));
        var sut = new AuthorizationService(reauth);

        AuthorizationDecision decision = sut.Authorize(Owner, Permission.ManageApiCredentials, Now());

        decision.IsGranted.Should().BeFalse();
        decision.Reason.Should().Contain("re-authentication");
    }

    [Fact]
    public async Task Authorize_OwnerWithValidReauthenticationGrant_GrantsDangerousAction()
    {
        var reauth = new OwnerReauthenticationService(new FakeOwnerCredentialVerifier(result: true));
        var sut = new AuthorizationService(reauth);
        OwnerReauthenticationChallenge challenge = reauth.RequestChallenge(Owner, Permission.ManageApiCredentials, Now());
        await reauth.VerifyChallengeAsync(challenge.Id, "correct".AsMemory(), Now(), CancellationToken.None);

        AuthorizationDecision decision = sut.Authorize(Owner, Permission.ManageApiCredentials, Now());

        decision.IsGranted.Should().BeTrue();
    }

    [Fact]
    public void Authorize_OwnerForNonDangerousAction_GrantsWithoutReauthentication()
    {
        var reauth = new OwnerReauthenticationService(new FakeOwnerCredentialVerifier(result: true));
        var sut = new AuthorizationService(reauth);

        AuthorizationDecision decision = sut.Authorize(Owner, Permission.EmergencyStop, Now());

        decision.IsGranted.Should().BeTrue();
    }
}
