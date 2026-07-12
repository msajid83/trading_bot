using TradingBot.Application.Diagnostics;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Tests.Diagnostics;

public sealed class HeartbeatTrackerTests
{
    private static Instant At(int secondsFromEpoch) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddSeconds(secondsFromEpoch));

    [Fact]
    public void GetLiveness_WithNoHeartbeatRecordedYet_IsNotLive()
    {
        var sut = new HeartbeatTracker();

        LivenessStatus status = sut.GetLiveness(At(100), TimeSpan.FromSeconds(30));

        status.IsLive.Should().BeFalse();
    }

    [Fact]
    public void GetLiveness_AfterARecentHeartbeat_IsLive()
    {
        var sut = new HeartbeatTracker();
        sut.RecordHeartbeat(At(95));

        LivenessStatus status = sut.GetLiveness(At(100), TimeSpan.FromSeconds(30));

        status.IsLive.Should().BeTrue();
    }

    [Fact]
    public void GetLiveness_AfterAStaleHeartbeat_IsNotLive()
    {
        var sut = new HeartbeatTracker();
        sut.RecordHeartbeat(At(10));

        LivenessStatus status = sut.GetLiveness(At(100), TimeSpan.FromSeconds(30));

        status.IsLive.Should().BeFalse();
    }

    [Fact]
    public void RecordHeartbeat_CalledAgain_ReplacesThePreviousTimestamp()
    {
        var sut = new HeartbeatTracker();
        sut.RecordHeartbeat(At(10));
        sut.RecordHeartbeat(At(95));

        LivenessStatus status = sut.GetLiveness(At(100), TimeSpan.FromSeconds(30));

        status.IsLive.Should().BeTrue();
        status.LastHeartbeatAtUtc.Should().Be(At(95));
    }

    [Fact]
    public async Task RecordHeartbeat_ConcurrentCalls_NeverThrowOrCorruptState()
    {
        var sut = new HeartbeatTracker();
        Instant[] instants = [.. Enumerable.Range(0, 100).Select(At)];

        var tasks = instants.Select(instant => Task.Run(() => sut.RecordHeartbeat(instant)));
        await Task.WhenAll(tasks);

        LivenessStatus status = sut.GetLiveness(At(200), TimeSpan.FromSeconds(300));
        status.IsLive.Should().BeTrue();
        status.LastHeartbeatAtUtc.Should().NotBeNull();
    }
}
