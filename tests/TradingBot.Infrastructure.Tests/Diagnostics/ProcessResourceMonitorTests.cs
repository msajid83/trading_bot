using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;
using TradingBot.Infrastructure.Diagnostics;

namespace TradingBot.Infrastructure.Tests.Diagnostics;

/// <summary>Integration tests against the real current process and the real temp drive
/// (docs_governance/06_Test_Strategy.md: "integration" tests) — there is no meaningful way to
/// fake <see cref="System.Diagnostics.Process"/>/<see cref="DriveInfo"/> here, so these assert on
/// sane bounds rather than exact values.</summary>
public sealed class ProcessResourceMonitorTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public async Task CaptureAsync_ReturnsAWellFormedSnapshot()
    {
        var sut = new ProcessResourceMonitor(Path.GetTempPath());

        ResourceSnapshot snapshot = await sut.CaptureAsync(Now(), CancellationToken.None);

        snapshot.CpuUsagePercent.Should().BeInRange(0m, 100m);
        snapshot.WorkingSetBytes.Should().BeGreaterThan(0);
        snapshot.DiskTotalBytes.Should().BeGreaterThan(0);
        snapshot.DiskFreeBytes.Should().BeLessThanOrEqualTo(snapshot.DiskTotalBytes);
    }

    [Fact]
    public async Task CaptureAsync_UsesTheSuppliedNowAsTheCapturedTimestamp()
    {
        var sut = new ProcessResourceMonitor(Path.GetTempPath());
        Instant now = Now();

        ResourceSnapshot snapshot = await sut.CaptureAsync(now, CancellationToken.None);

        snapshot.CapturedAtUtc.Should().Be(now);
    }
}
