using TradingBot.Domain.Deployment;

namespace TradingBot.Domain.Tests.Deployment;

public sealed class WindowsVersionInfoTests
{
    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        WindowsVersionInfo version = WindowsVersionInfo.Create(10, 0, 17763);

        version.Major.Should().Be(10);
        version.Minor.Should().Be(0);
        version.Build.Should().Be(17763);
    }

    [Fact]
    public void CompareTo_HigherBuildSameMajorMinor_IsGreater()
    {
        WindowsVersionInfo older = WindowsVersionInfo.Create(10, 0, 17763);
        WindowsVersionInfo newer = WindowsVersionInfo.Create(10, 0, 22631);

        newer.CompareTo(older).Should().BePositive();
        older.CompareTo(newer).Should().BeNegative();
    }

    [Fact]
    public void CompareTo_HigherMajor_IsGreaterRegardlessOfBuild()
    {
        WindowsVersionInfo windows10 = WindowsVersionInfo.Create(10, 0, 99999);
        WindowsVersionInfo windows11 = WindowsVersionInfo.Create(11, 0, 0);

        windows11.CompareTo(windows10).Should().BePositive();
    }

    [Fact]
    public void CompareTo_EqualVersions_IsZero()
    {
        WindowsVersionInfo a = WindowsVersionInfo.Create(10, 0, 17763);
        WindowsVersionInfo b = WindowsVersionInfo.Create(10, 0, 17763);

        a.CompareTo(b).Should().Be(0);
    }

    [Fact]
    public void Create_NegativeMajor_Throws()
    {
        Action act = () => WindowsVersionInfo.Create(-1, 0, 0);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void CompareTo_Null_Throws()
    {
        WindowsVersionInfo version = WindowsVersionInfo.Create(10, 0, 17763);

        Action act = () => version.CompareTo(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ToString_FormatsAsDottedTriple()
    {
        WindowsVersionInfo version = WindowsVersionInfo.Create(10, 0, 17763);

        version.ToString().Should().Be("10.0.17763");
    }
}
