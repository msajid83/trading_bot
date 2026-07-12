using TradingBot.Application.Exchange;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Exchange;
using TradingBot.Domain.Primitives;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

public sealed class ExchangeClockDriftReadinessCheckTests
{
    private static readonly DateTimeOffset Epoch = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static Instant At(int millisecondsFromEpoch) => Instant.FromUtc(Epoch.AddMilliseconds(millisecondsFromEpoch));

    private static ExchangeTimeSample SampleWithDrift(double driftMilliseconds) =>
        ExchangeTimeSample.Create(At(0), At(0), At((int)driftMilliseconds));

    [Fact]
    public async Task CheckAsync_WithSmallDrift_IsHealthy()
    {
        var timeClient = new FakeExchangeTimeClient { SampleToReturn = SampleWithDrift(10) };
        var sut = new ExchangeClockDriftReadinessCheck(timeClient, degradedThresholdMilliseconds: 1000, unhealthyThresholdMilliseconds: 5000);

        ReadinessCheckResult result = await sut.CheckAsync(At(0), CancellationToken.None);

        result.Name.Should().Be("ExchangeClockDrift");
        result.Status.Should().Be(ReadinessStatus.Healthy);
    }

    [Fact]
    public async Task CheckAsync_WithModerateDrift_IsDegraded()
    {
        var timeClient = new FakeExchangeTimeClient { SampleToReturn = SampleWithDrift(2000) };
        var sut = new ExchangeClockDriftReadinessCheck(timeClient, degradedThresholdMilliseconds: 1000, unhealthyThresholdMilliseconds: 5000);

        ReadinessCheckResult result = await sut.CheckAsync(At(0), CancellationToken.None);

        result.Status.Should().Be(ReadinessStatus.Degraded);
    }

    [Fact]
    public async Task CheckAsync_WithLargeDrift_IsUnhealthy()
    {
        var timeClient = new FakeExchangeTimeClient { SampleToReturn = SampleWithDrift(10_000) };
        var sut = new ExchangeClockDriftReadinessCheck(timeClient, degradedThresholdMilliseconds: 1000, unhealthyThresholdMilliseconds: 5000);

        ReadinessCheckResult result = await sut.CheckAsync(At(0), CancellationToken.None);

        result.Status.Should().Be(ReadinessStatus.Unhealthy);
    }

    [Fact]
    public async Task CheckAsync_WithLargeNegativeDrift_IsUnhealthy()
    {
        // The server clock could equally be behind the local clock; magnitude is what matters.
        var timeClient = new FakeExchangeTimeClient { SampleToReturn = SampleWithDrift(-10_000) };
        var sut = new ExchangeClockDriftReadinessCheck(timeClient, degradedThresholdMilliseconds: 1000, unhealthyThresholdMilliseconds: 5000);

        ReadinessCheckResult result = await sut.CheckAsync(At(0), CancellationToken.None);

        result.Status.Should().Be(ReadinessStatus.Unhealthy);
    }

    [Fact]
    public async Task CheckAsync_WhenExchangeUnreachable_IsUnhealthyRatherThanThrowing()
    {
        var timeClient = new FakeExchangeTimeClient { ExceptionToThrow = new ExchangeRequestException("simulated network failure") };
        var sut = new ExchangeClockDriftReadinessCheck(timeClient, degradedThresholdMilliseconds: 1000, unhealthyThresholdMilliseconds: 5000);

        ReadinessCheckResult result = await sut.CheckAsync(At(0), CancellationToken.None);

        result.Status.Should().Be(ReadinessStatus.Unhealthy);
        result.Detail.Should().Contain("simulated network failure");
    }
}
