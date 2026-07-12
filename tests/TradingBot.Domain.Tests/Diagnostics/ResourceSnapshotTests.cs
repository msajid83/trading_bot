using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Diagnostics;

public sealed class ResourceSnapshotTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void Create_WithValidArguments_PopulatesAllFields()
    {
        Instant now = Now();

        ResourceSnapshot snapshot = ResourceSnapshot.Create(now, 42.5m, 1_000, 5_000, 10_000);

        snapshot.CapturedAtUtc.Should().Be(now);
        snapshot.CpuUsagePercent.Should().Be(42.5m);
        snapshot.WorkingSetBytes.Should().Be(1_000);
        snapshot.DiskFreeBytes.Should().Be(5_000);
        snapshot.DiskTotalBytes.Should().Be(10_000);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(100.01)]
    public void Create_WithOutOfRangeCpuPercent_Throws(decimal cpuUsagePercent)
    {
        Action act = () => ResourceSnapshot.Create(Now(), cpuUsagePercent, 0, 0, 0);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithNegativeWorkingSet_Throws()
    {
        Action act = () => ResourceSnapshot.Create(Now(), 0m, -1, 0, 0);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithNegativeDiskFree_Throws()
    {
        Action act = () => ResourceSnapshot.Create(Now(), 0m, 0, -1, 100);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithNegativeDiskTotal_Throws()
    {
        Action act = () => ResourceSnapshot.Create(Now(), 0m, 0, 0, -1);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithDiskFreeExceedingDiskTotal_Throws()
    {
        Action act = () => ResourceSnapshot.Create(Now(), 0m, 0, 200, 100);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void DiskFreePercent_ComputesCorrectly()
    {
        ResourceSnapshot snapshot = ResourceSnapshot.Create(Now(), 0m, 0, 25, 100);

        snapshot.DiskFreePercent.Should().Be(25m);
    }

    [Fact]
    public void DiskFreePercent_WithZeroDiskTotal_IsZeroRatherThanDivideByZero()
    {
        ResourceSnapshot snapshot = ResourceSnapshot.Create(Now(), 0m, 0, 0, 0);

        snapshot.DiskFreePercent.Should().Be(0m);
    }
}
