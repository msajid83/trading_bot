using TradingBot.Domain.Primitives;
using TradingBot.Domain.SupplyChain;

namespace TradingBot.Domain.Tests.SupplyChain;

public sealed class DependencyScanReportTests
{
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    // ---- Normal ----

    [Fact]
    public void Create_NoFindings_HasNoBlockingFindings()
    {
        DependencyScanReport report = DependencyScanReport.Create(At, []);

        report.HasBlockingFindings.Should().BeFalse();
    }

    [Theory]
    [InlineData(VulnerabilitySeverity.High)]
    [InlineData(VulnerabilitySeverity.Critical)]
    public void Create_HighOrCriticalFinding_HasBlockingFindings(VulnerabilitySeverity severity)
    {
        DependencyScanReport report = DependencyScanReport.Create(
            At, [new VulnerabilityFinding("Some.Package", "1.0.0", severity, "https://example.invalid/advisory")]);

        report.HasBlockingFindings.Should().BeTrue();
    }

    // ---- Boundary ----

    [Theory]
    [InlineData(VulnerabilitySeverity.Low)]
    [InlineData(VulnerabilitySeverity.Moderate)]
    public void Create_LowOrModerateOnlyFindings_DoesNotBlock(VulnerabilitySeverity severity)
    {
        DependencyScanReport report = DependencyScanReport.Create(
            At, [new VulnerabilityFinding("Some.Package", "1.0.0", severity, "https://example.invalid/advisory")]);

        report.HasBlockingFindings.Should().BeFalse();
    }

    // ---- Failure ----

    [Fact]
    public void Create_NullFindings_Throws()
    {
        Action act = () => DependencyScanReport.Create(At, null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
