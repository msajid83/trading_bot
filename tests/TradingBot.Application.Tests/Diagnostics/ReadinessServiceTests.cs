using TradingBot.Application.Diagnostics;
using TradingBot.Domain.Diagnostics;

namespace TradingBot.Application.Tests.Diagnostics;

public sealed class ReadinessServiceTests
{
    [Fact]
    public async Task GetReadinessAsync_WithNoChecks_IsHealthy()
    {
        var sut = new ReadinessService([], TimeProvider.System);

        ReadinessReport report = await sut.GetReadinessAsync(CancellationToken.None);

        report.OverallStatus.Should().Be(ReadinessStatus.Healthy);
        report.Checks.Should().BeEmpty();
    }

    [Fact]
    public async Task GetReadinessAsync_WithAllHealthyChecks_IsHealthy()
    {
        var sut = new ReadinessService(
            [new FakeReadinessCheck("A", ReadinessStatus.Healthy), new FakeReadinessCheck("B", ReadinessStatus.Healthy)],
            TimeProvider.System);

        ReadinessReport report = await sut.GetReadinessAsync(CancellationToken.None);

        report.OverallStatus.Should().Be(ReadinessStatus.Healthy);
        report.Checks.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetReadinessAsync_WithOneUnhealthyCheck_AggregatesToUnhealthy()
    {
        var sut = new ReadinessService(
            [new FakeReadinessCheck("A", ReadinessStatus.Healthy), new FakeReadinessCheck("B", ReadinessStatus.Unhealthy)],
            TimeProvider.System);

        ReadinessReport report = await sut.GetReadinessAsync(CancellationToken.None);

        report.OverallStatus.Should().Be(ReadinessStatus.Unhealthy);
    }

    [Fact]
    public async Task GetReadinessAsync_WhenACheckThrows_ReportsItAsUnhealthyInsteadOfPropagating()
    {
        var sut = new ReadinessService(
            [new FakeReadinessCheck("A", ReadinessStatus.Healthy), new ThrowingReadinessCheck()],
            TimeProvider.System);

        ReadinessReport report = await sut.GetReadinessAsync(CancellationToken.None);

        report.OverallStatus.Should().Be(ReadinessStatus.Unhealthy);
        report.Checks.Should().Contain(c => c.Status == ReadinessStatus.Unhealthy && c.Detail.Contains("simulated readiness check failure"));
    }

    [Fact]
    public async Task GetReadinessAsync_RunsEveryRegisteredCheckEvenAfterOneThrows()
    {
        var sut = new ReadinessService(
            [new ThrowingReadinessCheck(), new FakeReadinessCheck("B", ReadinessStatus.Healthy)],
            TimeProvider.System);

        ReadinessReport report = await sut.GetReadinessAsync(CancellationToken.None);

        report.Checks.Should().HaveCount(2);
        report.Checks.Should().Contain(c => c.Name == "B" && c.Status == ReadinessStatus.Healthy);
    }
}
