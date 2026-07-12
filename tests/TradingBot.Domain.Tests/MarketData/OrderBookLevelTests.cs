using TradingBot.Domain.MarketData;

namespace TradingBot.Domain.Tests.MarketData;

public sealed class OrderBookLevelTests
{
    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        OrderBookLevel level = OrderBookLevel.Create(50000m, 1.5m);

        level.Price.Should().Be(50000m);
        level.Quantity.Should().Be(1.5m);
    }

    [Fact]
    public void Create_WithZeroQuantity_IsAllowed()
    {
        // A zero-quantity level is a valid "remove this level" diff instruction.
        OrderBookLevel level = OrderBookLevel.Create(50000m, 0m);

        level.Quantity.Should().Be(0m);
    }

    [Fact]
    public void Create_WithZeroPrice_Throws()
    {
        Action act = () => OrderBookLevel.Create(0m, 1m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithNegativeQuantity_Throws()
    {
        Action act = () => OrderBookLevel.Create(50000m, -1m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
