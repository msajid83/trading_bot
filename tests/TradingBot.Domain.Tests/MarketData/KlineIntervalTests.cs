using TradingBot.Domain.MarketData;

namespace TradingBot.Domain.Tests.MarketData;

public sealed class KlineIntervalTests
{
    [Theory]
    [InlineData("1s")]
    [InlineData("1m")]
    [InlineData("5m")]
    [InlineData("4h")]
    [InlineData("1d")]
    [InlineData("1w")]
    [InlineData("1M")]
    [InlineData("15s")]
    public void Create_WithRecognizedShape_Succeeds(string value)
    {
        KlineInterval interval = KlineInterval.Create(value);

        interval.Value.Should().Be(value);
    }

    [Theory]
    [InlineData("bogus")]
    [InlineData("m1")]
    [InlineData("")]
    [InlineData(" ")]
    public void Create_WithUnrecognizedShape_Throws(string value)
    {
        Action act = () => KlineInterval.Create(value);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void OneMinute_IsAlreadyAConstructedInstance()
    {
        KlineInterval.OneMinute.Value.Should().Be("1m");
    }

    [Theory]
    [InlineData("1s", 1)]
    [InlineData("15s", 15)]
    [InlineData("1m", 60)]
    [InlineData("5m", 300)]
    [InlineData("4h", 14400)]
    [InlineData("1d", 86400)]
    [InlineData("1w", 604800)]
    public void TryGetFixedDuration_ForFixedLengthUnits_ReturnsTrueWithTheExpectedDuration(string value, int expectedSeconds)
    {
        KlineInterval interval = KlineInterval.Create(value);

        bool succeeded = interval.TryGetFixedDuration(out TimeSpan duration);

        succeeded.Should().BeTrue();
        duration.Should().Be(TimeSpan.FromSeconds(expectedSeconds));
    }

    [Fact]
    public void TryGetFixedDuration_ForMonth_ReturnsFalse()
    {
        KlineInterval interval = KlineInterval.Create("1M");

        bool succeeded = interval.TryGetFixedDuration(out TimeSpan duration);

        succeeded.Should().BeFalse();
        duration.Should().Be(TimeSpan.Zero);
    }
}
