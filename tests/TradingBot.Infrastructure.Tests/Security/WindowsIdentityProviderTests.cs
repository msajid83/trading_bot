using TradingBot.Application.Security;
using TradingBot.Infrastructure.Security;

namespace TradingBot.Infrastructure.Tests.Security;

public sealed class WindowsIdentityProviderTests
{
    [Fact]
    public void GetCurrentIdentity_ReturnsANonEmptySidAndAccountName()
    {
        var sut = new WindowsIdentityProvider();

        WindowsPrincipalInfo info = sut.GetCurrentIdentity();

        info.SecurityIdentifier.Should().NotBeNullOrWhiteSpace();
        info.SecurityIdentifier.Should().StartWith("S-1-");
        info.AccountName.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void GetCurrentIdentity_IsStableAcrossCalls()
    {
        var sut = new WindowsIdentityProvider();

        WindowsPrincipalInfo first = sut.GetCurrentIdentity();
        WindowsPrincipalInfo second = sut.GetCurrentIdentity();

        first.Should().Be(second);
    }
}
