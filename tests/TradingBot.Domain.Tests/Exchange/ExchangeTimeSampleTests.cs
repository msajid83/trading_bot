using TradingBot.Domain.Exchange;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Exchange;

public sealed class ExchangeTimeSampleTests
{
    private static readonly DateTimeOffset Epoch = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static Instant At(int millisecondsFromEpoch) => Instant.FromUtc(Epoch.AddMilliseconds(millisecondsFromEpoch));

    [Fact]
    public void Create_WithResponseBeforeRequest_Throws()
    {
        Action act = () => ExchangeTimeSample.Create(At(100), At(50), At(100));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void EstimatedDriftMilliseconds_WithNoLatencyAndNoDrift_IsZero()
    {
        // Sent and received at the same instant (zero measured latency); server time equal to
        // that instant means zero drift.
        ExchangeTimeSample sample = ExchangeTimeSample.Create(At(1000), At(1000), At(1000));

        sample.EstimatedDriftMilliseconds.Should().Be(0);
    }

    [Fact]
    public void EstimatedDriftMilliseconds_UsesTheMidpointOfSentAndReceived()
    {
        // Sent at 0, received at 100 (round-trip = 100ms); server reports 1050, exactly 1000ms
        // ahead of the midpoint (50) — a naive comparison against "received" (100) would
        // under-report the drift as 950ms instead.
        ExchangeTimeSample sample = ExchangeTimeSample.Create(At(0), At(100), At(1050));

        sample.EstimatedDriftMilliseconds.Should().BeApproximately(1000, 0.001);
    }

    [Fact]
    public void EstimatedDriftMilliseconds_WhenServerIsBehindLocal_IsNegative()
    {
        ExchangeTimeSample sample = ExchangeTimeSample.Create(At(0), At(0), At(-500));

        sample.EstimatedDriftMilliseconds.Should().Be(-500);
    }
}
