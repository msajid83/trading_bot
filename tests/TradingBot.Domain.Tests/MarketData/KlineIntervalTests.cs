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
}
