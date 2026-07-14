using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;
using TradingBot.Infrastructure.Diagnostics;

namespace TradingBot.Infrastructure.Tests.Resilience;

/// <summary>Soak-style coverage for <see cref="DiskSpaceReadinessCheck"/> and
/// <see cref="ProcessResourceMonitor"/> beyond <c>Diagnostics.DiskSpaceReadinessCheckTests</c>'s
/// single-call cases: many repeated sequential/concurrent probes, the shape a long-running
/// Service's periodic readiness/resource-sampling loop actually exercises them under. Exact
/// byte-level boundary assertions against the real drive are deliberately avoided here (unlike
/// the existing "well below"/"well above"/~1.5x-ratio tests) — background disk activity on a real
/// machine can shift free space between reading a threshold and running the check, making an
/// exact-equality boundary assertion flaky rather than meaningful.</summary>
public sealed class DiskAndResourceMonitorSoakTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    // ---- Soak: many repeated sequential probes never destabilize or throw ----

    [Fact]
    public async Task CheckAsync_ManyRepeatedProbes_AlwaysCompletesWithAConsistentResult()
    {
        var sut = new DiskSpaceReadinessCheck(Path.GetTempPath(), minimumFreeBytes: 1);

        for (int i = 0; i < 500; i++)
        {
            ReadinessCheckResult result = await sut.CheckAsync(Now(), CancellationToken.None);
            result.Status.Should().Be(ReadinessStatus.Healthy);
        }
    }

    [Fact]
    public async Task CaptureAsync_ManyRepeatedSamples_NeverThrowsAndAlwaysReturnsPlausibleValues()
    {
        var sut = new ProcessResourceMonitor(Path.GetTempPath());

        for (int i = 0; i < 500; i++)
        {
            ResourceSnapshot snapshot = await sut.CaptureAsync(Now(), CancellationToken.None);

            snapshot.CpuUsagePercent.Should().BeInRange(0m, 100m);
            snapshot.WorkingSetBytes.Should().BeGreaterThan(0);
            snapshot.DiskFreeBytes.Should().BeGreaterThanOrEqualTo(0);
        }
    }

    // ---- Concurrency: many concurrent samplers never corrupt or throw ----

    [Fact]
    public async Task CaptureAsync_ManyConcurrentCalls_AllCompleteSuccessfully()
    {
        var sut = new ProcessResourceMonitor(Path.GetTempPath());

        IEnumerable<Task<ResourceSnapshot>> tasks = Enumerable.Range(0, 50).Select(_ => sut.CaptureAsync(Now(), CancellationToken.None));

        ResourceSnapshot[] snapshots = await Task.WhenAll(tasks);

        snapshots.Should().OnlyContain(s => s.CpuUsagePercent >= 0m && s.CpuUsagePercent <= 100m);
    }
}
