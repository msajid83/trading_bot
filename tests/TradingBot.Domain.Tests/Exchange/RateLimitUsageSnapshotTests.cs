using TradingBot.Domain.Exchange;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Exchange;

public sealed class RateLimitUsageSnapshotTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void RateLimitHeaderReading_Create_WithValidArguments_PopulatesFields()
    {
        RateLimitHeaderReading reading = RateLimitHeaderReading.Create("X-MBX-USED-WEIGHT-1M", 42);

        reading.HeaderName.Should().Be("X-MBX-USED-WEIGHT-1M");
        reading.Value.Should().Be(42);
    }

    [Fact]
    public void RateLimitHeaderReading_Create_WithNegativeValue_Throws()
    {
        Action act = () => RateLimitHeaderReading.Create("X-MBX-USED-WEIGHT-1M", -1);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void RateLimitHeaderReading_Create_WithBlankHeaderName_Throws(string? headerName)
    {
        Action act = () => RateLimitHeaderReading.Create(headerName!, 1);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void RateLimitUsageSnapshot_Create_WithValidArguments_PopulatesFields()
    {
        Instant now = Now();
        RateLimitHeaderReading reading = RateLimitHeaderReading.Create("X-MBX-USED-WEIGHT-1M", 42);

        RateLimitUsageSnapshot snapshot = RateLimitUsageSnapshot.Create([reading], now);

        snapshot.Readings.Should().ContainSingle().Which.Should().Be(reading);
        snapshot.ObservedAtUtc.Should().Be(now);
    }

    [Fact]
    public void RateLimitUsageSnapshot_Create_WithNullReadings_Throws()
    {
        Action act = () => RateLimitUsageSnapshot.Create(null!, Now());

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void RateLimitUsageSnapshot_Create_WithEmptyReadings_IsValid()
    {
        RateLimitUsageSnapshot snapshot = RateLimitUsageSnapshot.Create([], Now());

        snapshot.Readings.Should().BeEmpty();
    }
}
