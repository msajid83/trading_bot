using TradingBot.Application.Diagnostics;
using TradingBot.Application.Tests.Diagnostics;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Tests.Resilience;

/// <summary>
/// Chaos-style coverage for <see cref="ReadinessService"/> beyond
/// <c>Diagnostics.ReadinessServiceTests</c>'s single/paired-failure cases: several independent
/// dependencies failing simultaneously in different ways at once (a revoked-API-key-style thrown
/// exception, a disk-space-style Unhealthy result, and a clock-drift-style Degraded result all in
/// the same probe) — the realistic "everything goes wrong together during an outage" shape — plus
/// the one case <see cref="IReadinessCheck"/>'s own contract deliberately does not swallow:
/// cancellation propagating rather than being reported as Unhealthy.
/// </summary>
public sealed class ReadinessServiceChaosTests
{
    private sealed class CancellingReadinessCheck : IReadinessCheck
    {
        public Task<ReadinessCheckResult> CheckAsync(Instant now, CancellationToken cancellationToken) =>
            throw new OperationCanceledException("simulated cancellation mid-check");
    }

    // ---- Chaos: multiple simultaneous independent failure modes ----

    [Fact]
    public async Task GetReadinessAsync_CascadingFailureAcrossEveryDependencyAtOnce_AggregatesToUnhealthy()
    {
        var sut = new ReadinessService(
            [
                new FakeReadinessCheck("RevokedApiKey", ReadinessStatus.Unhealthy, "Could not verify account permissions: 401 Unauthorized"),
                new FakeReadinessCheck("DiskSpace", ReadinessStatus.Unhealthy, "0 bytes free"),
                new FakeReadinessCheck("Database", ReadinessStatus.Unhealthy, "connection refused"),
                new FakeReadinessCheck("ExchangeClockDrift", ReadinessStatus.Degraded, "drift 1200ms"),
                new ThrowingReadinessCheck(),
            ],
            TimeProvider.System);

        ReadinessReport report = await sut.GetReadinessAsync(CancellationToken.None);

        report.OverallStatus.Should().Be(ReadinessStatus.Unhealthy);
        report.Checks.Should().HaveCount(5, "every registered check must still run even though several fail simultaneously");
        report.IsReady.Should().BeFalse();
    }

    [Fact]
    public async Task GetReadinessAsync_OnlyDegradedChecksFailing_AggregatesToDegradedNotUnhealthy()
    {
        var sut = new ReadinessService(
            [
                new FakeReadinessCheck("A", ReadinessStatus.Healthy),
                new FakeReadinessCheck("ExchangeClockDrift", ReadinessStatus.Degraded, "drift 1200ms"),
                new FakeReadinessCheck("DiskSpace", ReadinessStatus.Degraded, "below twice the minimum"),
            ],
            TimeProvider.System);

        ReadinessReport report = await sut.GetReadinessAsync(CancellationToken.None);

        report.OverallStatus.Should().Be(ReadinessStatus.Degraded);
    }

    // ---- Failure: cancellation is not swallowed as Unhealthy ----

    [Fact]
    public async Task GetReadinessAsync_ACheckThrowsOperationCanceledException_PropagatesRatherThanReportingUnhealthy()
    {
        var sut = new ReadinessService(
            [new FakeReadinessCheck("A", ReadinessStatus.Healthy), new CancellingReadinessCheck()],
            TimeProvider.System);

        Func<Task> act = () => sut.GetReadinessAsync(CancellationToken.None);

        await act.Should().ThrowAsync<OperationCanceledException>(
            "cancellation is a control-flow signal, not a dependency failure, and must not be reported as a fake Unhealthy result");
    }

    // ---- Soak: many repeated probes under sustained combined failure never leak or destabilize ----

    [Fact]
    public async Task GetReadinessAsync_RepeatedProbesUnderSustainedFailure_AlwaysReportsTheSameAggregateOutcome()
    {
        var sut = new ReadinessService(
            [
                new FakeReadinessCheck("Database", ReadinessStatus.Unhealthy),
                new ThrowingReadinessCheck(),
                new FakeReadinessCheck("DiskSpace", ReadinessStatus.Healthy),
            ],
            TimeProvider.System);

        for (int i = 0; i < 200; i++)
        {
            ReadinessReport report = await sut.GetReadinessAsync(CancellationToken.None);
            report.OverallStatus.Should().Be(ReadinessStatus.Unhealthy);
            report.Checks.Should().HaveCount(3);
        }
    }
}
