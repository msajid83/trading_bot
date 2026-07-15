using TradingBot.Domain.Deployment;

namespace TradingBot.Domain.Tests.Deployment;

public sealed class SupportedWindowsPolicyTests
{
    [Fact]
    public void Default_IsWindows10Version1809OrLater()
    {
        SupportedWindowsPolicy policy = SupportedWindowsPolicy.Default;

        policy.MinimumVersion.Major.Should().Be(10);
        policy.MinimumVersion.Build.Should().Be(17763);
    }

    [Fact]
    public void Create_NullMinimumVersion_Throws()
    {
        Action act = () => SupportedWindowsPolicy.Create(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Create_WithValidVersion_Succeeds()
    {
        WindowsVersionInfo version = WindowsVersionInfo.Create(11, 0, 22000);

        SupportedWindowsPolicy policy = SupportedWindowsPolicy.Create(version);

        policy.MinimumVersion.Should().Be(version);
    }
}
