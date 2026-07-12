using TradingBot.Domain.Account;

namespace TradingBot.Domain.Tests.Account;

public sealed class ExchangeOrderTypeTests
{
    [Theory]
    [InlineData("LIMIT")]
    [InlineData("MARKET")]
    [InlineData("STOP_LOSS_LIMIT")]
    [InlineData("TAKE_PROFIT_LIMIT")]
    [InlineData("LIMIT_MAKER")]
    public void Create_WithAnyBinanceOrderType_Succeeds(string value)
    {
        // Deliberately wider than Orders.OrderType (Market/Limit only) — this represents
        // exchange-reported history, which can include order types this platform doesn't yet
        // place itself.
        ExchangeOrderType.Create(value).Value.Should().Be(value);
    }

    [Fact]
    public void Create_NormalizesCase()
    {
        ExchangeOrderType.Create("limit").Value.Should().Be("LIMIT");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Create_WithBlankValue_Throws(string? value)
    {
        Action act = () => ExchangeOrderType.Create(value!);

        act.Should().Throw<ArgumentException>();
    }
}
