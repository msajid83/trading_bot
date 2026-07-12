using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Diagnostics;

public sealed class LivenessStatusTests
{
    private static Instant At(int secondsFromEpoch) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddSeconds(secondsFromEpoch));

    [Fact]
    public void Evaluate_WithNoHeartbeatYet_IsNotLive()
    {
        LivenessStatus status = LivenessStatus.Evaluate(null, At(100), TimeSpan.FromSeconds(30));

        status.IsLive.Should().BeFalse();
        status.LastHeartbeatAtUtc.Should().BeNull();
    }

    [Fact]
    public void Evaluate_WithRecentHeartbeat_IsLive()
    {
        LivenessStatus status = LivenessStatus.Evaluate(At(90), At(100), TimeSpan.FromSeconds(30));

        status.IsLive.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WithHeartbeatExactlyAtThreshold_IsLive()
    {
        LivenessStatus status = LivenessStatus.Evaluate(At(70), At(100), TimeSpan.FromSeconds(30));

        status.IsLive.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WithHeartbeatBeyondThreshold_IsNotLive()
    {
        LivenessStatus status = LivenessStatus.Evaluate(At(69), At(100), TimeSpan.FromSeconds(30));

        status.IsLive.Should().BeFalse();
    }

    [Fact]
    public void Evaluate_AlwaysReportsTheEvaluationTimeAsCheckedAtUtc()
    {
        Instant now = At(100);

        LivenessStatus status = LivenessStatus.Evaluate(At(90), now, TimeSpan.FromSeconds(30));

        status.CheckedAtUtc.Should().Be(now);
    }
}
