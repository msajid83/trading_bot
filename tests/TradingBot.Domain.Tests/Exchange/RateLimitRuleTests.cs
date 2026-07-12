using TradingBot.Domain.Exchange;

namespace TradingBot.Domain.Tests.Exchange;

public sealed class RateLimitRuleTests
{
    [Fact]
    public void Create_WithValidArguments_NormalizesTypeAndInterval()
    {
        RateLimitRule rule = RateLimitRule.Create(" request_weight ", " minute ", 1, 1200);

        rule.RateLimitType.Should().Be("REQUEST_WEIGHT");
        rule.Interval.Should().Be("MINUTE");
        rule.IntervalNum.Should().Be(1);
        rule.Limit.Should().Be(1200);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Create_WithBlankRateLimitType_Throws(string? rateLimitType)
    {
        Action act = () => RateLimitRule.Create(rateLimitType!, "MINUTE", 1, 1200);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithZeroIntervalNum_Throws()
    {
        Action act = () => RateLimitRule.Create("REQUEST_WEIGHT", "MINUTE", 0, 1200);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithZeroLimit_Throws()
    {
        Action act = () => RateLimitRule.Create("REQUEST_WEIGHT", "MINUTE", 1, 0);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithUnrecognizedRateLimitType_StillSucceeds()
    {
        // The exchange can introduce new rate-limit types; this must not be a closed set.
        RateLimitRule rule = RateLimitRule.Create("SOME_FUTURE_TYPE", "DAY", 1, 1);

        rule.RateLimitType.Should().Be("SOME_FUTURE_TYPE");
    }
}
