using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.ValueObjects;

public sealed class PriceTests
{
    [Fact]
    public void Create_WithPositiveValue_Succeeds()
    {
        Price.Create(100.5m).Value.Should().Be(100.5m);
    }

    [Fact]
    public void Create_WithZero_Throws()
    {
        Action act = () => Price.Create(0m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithNegativeValue_Throws()
    {
        Action act = () => Price.Create(-1m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void MultiplyOperator_ScalesValue()
    {
        Price price = Price.Create(100m);

        Price result = price * 1.05m;

        result.Value.Should().Be(105m);
    }

    [Fact]
    public void MultiplyOperator_ResultingInZeroOrNegative_Throws()
    {
        Price price = Price.Create(100m);

        Action act = () => _ = price * 0m;

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
