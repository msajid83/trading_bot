using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;
using TradingBot.Infrastructure.Diagnostics;

namespace TradingBot.Infrastructure.Tests.Diagnostics;

/// <summary>Integration tests against the real temp drive — thresholds are derived from the
/// drive's actual free space at test time so Healthy/Degraded/Unhealthy are each reachable
/// deterministically without a fake <see cref="DriveInfo"/>.</summary>
public sealed class DiskSpaceReadinessCheckTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static long ActualFreeBytes() =>
        new DriveInfo(Path.GetPathRoot(Path.GetTempPath())!).AvailableFreeSpace;

    [Fact]
    public async Task CheckAsync_WithThresholdWellBelowActualFreeSpace_IsHealthy()
    {
        var sut = new DiskSpaceReadinessCheck(Path.GetTempPath(), minimumFreeBytes: 1);

        ReadinessCheckResult result = await sut.CheckAsync(Now(), CancellationToken.None);

        result.Name.Should().Be("DiskSpace");
        result.Status.Should().Be(ReadinessStatus.Healthy);
    }

    [Fact]
    public async Task CheckAsync_WithThresholdWellAboveActualFreeSpace_IsUnhealthy()
    {
        var sut = new DiskSpaceReadinessCheck(Path.GetTempPath(), minimumFreeBytes: long.MaxValue / 2);

        ReadinessCheckResult result = await sut.CheckAsync(Now(), CancellationToken.None);

        result.Status.Should().Be(ReadinessStatus.Unhealthy);
    }

    [Fact]
    public async Task CheckAsync_WithFreeSpaceBetweenOneAndTwoTimesTheThreshold_IsDegraded()
    {
        // actualFree / minimum ~= 1.5, i.e. minimum <= actualFree < minimum * 2.
        long minimumFreeBytes = (long)(ActualFreeBytes() / 1.5);
        var sut = new DiskSpaceReadinessCheck(Path.GetTempPath(), minimumFreeBytes);

        ReadinessCheckResult result = await sut.CheckAsync(Now(), CancellationToken.None);

        result.Status.Should().Be(ReadinessStatus.Degraded);
    }
}
