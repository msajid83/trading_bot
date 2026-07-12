using TradingBot.Application.Diagnostics;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Tests.Diagnostics;

public sealed class ResourceSnapshotTrackerTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void Latest_BeforeAnyUpdate_IsNull()
    {
        var sut = new ResourceSnapshotTracker();

        sut.Latest.Should().BeNull();
    }

    [Fact]
    public void Update_ThenLatest_ReturnsTheSnapshot()
    {
        var sut = new ResourceSnapshotTracker();
        ResourceSnapshot snapshot = ResourceSnapshot.Create(Now(), 1m, 1, 1, 2);

        sut.Update(snapshot);

        sut.Latest.Should().Be(snapshot);
    }

    [Fact]
    public void Update_CalledAgain_ReplacesThePreviousSnapshot()
    {
        var sut = new ResourceSnapshotTracker();
        sut.Update(ResourceSnapshot.Create(Now(), 1m, 1, 1, 2));
        ResourceSnapshot second = ResourceSnapshot.Create(Now(), 2m, 2, 2, 4);

        sut.Update(second);

        sut.Latest.Should().Be(second);
    }
}
