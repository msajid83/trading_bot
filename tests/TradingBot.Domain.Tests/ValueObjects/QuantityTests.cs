using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.ValueObjects;

public sealed class QuantityTests
{
    [Fact]
    public void Create_WithZero_Throws()
    {
        Action act = () => Quantity.Create(0m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void AddOperator_SumsValues()
    {
        Quantity left = Quantity.Create(1.5m);
        Quantity right = Quantity.Create(2.5m);

        (left + right).Value.Should().Be(4m);
    }

    [Fact]
    public void ComparisonOperators_CompareUnderlyingValue()
    {
        Quantity smaller = Quantity.Create(1m);
        Quantity smallerCopy = Quantity.Create(1m);
        Quantity larger = Quantity.Create(2m);

        (smaller < larger).Should().BeTrue();
        (larger > smaller).Should().BeTrue();
        (smaller <= smallerCopy).Should().BeTrue();
        (smaller >= smallerCopy).Should().BeTrue();
    }
}
