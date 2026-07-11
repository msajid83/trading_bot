using TradingBot.Domain.Security;
using TradingBot.Infrastructure.Security;

namespace TradingBot.Infrastructure.Tests.Security;

public sealed class WindowsLogonOwnerCredentialVerifierTests
{
    [Fact]
    public async Task VerifyAsync_WhenLogonSucceeds_ReturnsTrue()
    {
        var invoker = new FakeWin32LogonInvoker(shouldSucceed: true);
        var sut = new WindowsLogonOwnerCredentialVerifier(invoker);
        UserIdentity subject = UserIdentity.Create("S-1-5-21-owner", @"CONTOSO\jane", Role.Owner);

        bool result = await sut.VerifyAsync(subject, "correct-password".AsMemory(), CancellationToken.None);

        result.Should().BeTrue();
    }

    [Fact]
    public async Task VerifyAsync_WhenLogonFails_ReturnsFalse()
    {
        var invoker = new FakeWin32LogonInvoker(shouldSucceed: false);
        var sut = new WindowsLogonOwnerCredentialVerifier(invoker);
        UserIdentity subject = UserIdentity.Create("S-1-5-21-owner", @"CONTOSO\jane", Role.Owner);

        bool result = await sut.VerifyAsync(subject, "wrong-password".AsMemory(), CancellationToken.None);

        result.Should().BeFalse();
    }

    [Fact]
    public async Task VerifyAsync_SplitsDomainAndUsernameFromDisplayName()
    {
        var invoker = new FakeWin32LogonInvoker(shouldSucceed: true);
        var sut = new WindowsLogonOwnerCredentialVerifier(invoker);
        UserIdentity subject = UserIdentity.Create("S-1-5-21-owner", @"CONTOSO\jane", Role.Owner);

        await sut.VerifyAsync(subject, "pw".AsMemory(), CancellationToken.None);

        invoker.LastDomain.Should().Be("CONTOSO");
        invoker.LastUsername.Should().Be("jane");
    }

    [Fact]
    public async Task VerifyAsync_WithNoDomainSeparator_TreatsWholeNameAsUsername()
    {
        var invoker = new FakeWin32LogonInvoker(shouldSucceed: true);
        var sut = new WindowsLogonOwnerCredentialVerifier(invoker);
        UserIdentity subject = UserIdentity.Create("S-1-5-21-owner", "localjane", Role.Owner);

        await sut.VerifyAsync(subject, "pw".AsMemory(), CancellationToken.None);

        invoker.LastDomain.Should().BeNull();
        invoker.LastUsername.Should().Be("localjane");
    }

    [Fact]
    public async Task VerifyAsync_PassesSuppliedSecretThrough()
    {
        var invoker = new FakeWin32LogonInvoker(shouldSucceed: true);
        var sut = new WindowsLogonOwnerCredentialVerifier(invoker);
        UserIdentity subject = UserIdentity.Create("S-1-5-21-owner", "jane", Role.Owner);

        await sut.VerifyAsync(subject, "my-password".AsMemory(), CancellationToken.None);

        invoker.LastPassword.Should().Be("my-password");
    }
}
