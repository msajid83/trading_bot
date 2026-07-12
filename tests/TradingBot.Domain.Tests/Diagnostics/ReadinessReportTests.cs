using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Diagnostics;

public sealed class ReadinessReportTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static ReadinessCheckResult Check(string name, ReadinessStatus status) =>
        ReadinessCheckResult.Create(name, status, "detail", Now());

    [Fact]
    public void Create_WithNoChecks_IsHealthy()
    {
        ReadinessReport report = ReadinessReport.Create([], Now());

        report.OverallStatus.Should().Be(ReadinessStatus.Healthy);
        report.IsReady.Should().BeTrue();
    }

    [Fact]
    public void Create_WithAllHealthyChecks_IsHealthy()
    {
        ReadinessReport report = ReadinessReport.Create(
            [Check("A", ReadinessStatus.Healthy), Check("B", ReadinessStatus.Healthy)], Now());

        report.OverallStatus.Should().Be(ReadinessStatus.Healthy);
        report.IsReady.Should().BeTrue();
    }

    [Fact]
    public void Create_WithOneDegradedCheck_IsDegradedAndNotReady()
    {
        ReadinessReport report = ReadinessReport.Create(
            [Check("A", ReadinessStatus.Healthy), Check("B", ReadinessStatus.Degraded)], Now());

        report.OverallStatus.Should().Be(ReadinessStatus.Degraded);
        report.IsReady.Should().BeFalse();
    }

    [Fact]
    public void Create_WithOneUnhealthyCheck_IsUnhealthyEvenAlongsideDegraded()
    {
        ReadinessReport report = ReadinessReport.Create(
            [Check("A", ReadinessStatus.Degraded), Check("B", ReadinessStatus.Unhealthy)], Now());

        report.OverallStatus.Should().Be(ReadinessStatus.Unhealthy);
        report.IsReady.Should().BeFalse();
    }

    [Fact]
    public void Create_WithNullChecks_Throws()
    {
        Action act = () => ReadinessReport.Create(null!, Now());

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Create_PreservesCheckOrder()
    {
        ReadinessCheckResult first = Check("A", ReadinessStatus.Healthy);
        ReadinessCheckResult second = Check("B", ReadinessStatus.Healthy);

        ReadinessReport report = ReadinessReport.Create([first, second], Now());

        report.Checks.Should().ContainInOrder(first, second);
    }
}
