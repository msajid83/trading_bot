using TradingBot.Domain.Deployment;

namespace TradingBot.Domain.Tests.Deployment;

public sealed class WindowsSupportValidatorTests
{
    // ---- Normal ----

    [Fact]
    public void Validate_VersionAboveMinimum_Supported()
    {
        WindowsVersionInfo actual = WindowsVersionInfo.Create(10, 0, 22631);

        WindowsSupportValidationResult result = WindowsSupportValidator.Validate(actual, SupportedWindowsPolicy.Default);

        result.Supported.Should().BeTrue();
    }

    [Fact]
    public void Validate_VersionBelowMinimum_NotSupported()
    {
        WindowsVersionInfo actual = WindowsVersionInfo.Create(6, 1, 7601); // Windows 7

        WindowsSupportValidationResult result = WindowsSupportValidator.Validate(actual, SupportedWindowsPolicy.Default);

        result.Supported.Should().BeFalse();
        result.Explanation.Should().Contain("below the minimum");
    }

    // ---- Boundary ----

    [Fact]
    public void Validate_VersionExactlyAtMinimum_Supported()
    {
        WindowsSupportValidationResult result = WindowsSupportValidator.Validate(SupportedWindowsPolicy.Default.MinimumVersion, SupportedWindowsPolicy.Default);

        result.Supported.Should().BeTrue();
    }

    [Fact]
    public void Validate_OneBuildBelowMinimum_NotSupported()
    {
        WindowsVersionInfo actual = WindowsVersionInfo.Create(
            SupportedWindowsPolicy.Default.MinimumVersion.Major,
            SupportedWindowsPolicy.Default.MinimumVersion.Minor,
            SupportedWindowsPolicy.Default.MinimumVersion.Build - 1);

        WindowsSupportValidationResult result = WindowsSupportValidator.Validate(actual, SupportedWindowsPolicy.Default);

        result.Supported.Should().BeFalse();
    }

    // ---- Failure ----

    [Fact]
    public void Validate_NullActual_Throws()
    {
        Action act = () => WindowsSupportValidator.Validate(null!, SupportedWindowsPolicy.Default);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Validate_NullPolicy_Throws()
    {
        Action act = () => WindowsSupportValidator.Validate(WindowsVersionInfo.Create(10, 0, 22631), null!);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- Concurrency ----

    [Fact]
    public void Validate_ManyParallelCalls_AllProduceEquivalentResults()
    {
        WindowsVersionInfo actual = WindowsVersionInfo.Create(10, 0, 22631);
        var results = new WindowsSupportValidationResult[20];

        Parallel.For(0, 20, i => results[i] = WindowsSupportValidator.Validate(actual, SupportedWindowsPolicy.Default));

        results.Should().AllSatisfy(r => r.Should().BeEquivalentTo(results[0]));
    }
}
