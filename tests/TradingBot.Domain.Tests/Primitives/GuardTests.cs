using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Primitives;

public sealed class GuardTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AgainstNullOrWhiteSpace_WithBlankValue_Throws(string? value)
    {
        Action act = () => Guard.AgainstNullOrWhiteSpace(value, "param");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AgainstNullOrWhiteSpace_WithValue_ReturnsIt()
    {
        Guard.AgainstNullOrWhiteSpace("value", "param").Should().Be("value");
    }

    [Fact]
    public void AgainstNegative_WithNegativeValue_Throws()
    {
        Action act = () => Guard.AgainstNegative(-0.01m, "param");

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void AgainstNegative_WithZero_Succeeds()
    {
        Guard.AgainstNegative(0m, "param").Should().Be(0m);
    }

    [Fact]
    public void AgainstNegativeOrZero_WithZero_Throws()
    {
        Action act = () => Guard.AgainstNegativeOrZero(0m, "param");

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AgainstNegativeOrZero_Int_WithNonPositiveValue_Throws(int value)
    {
        Action act = () => Guard.AgainstNegativeOrZero(value, "param");

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void AgainstNegativeOrZero_Int_WithPositiveValue_ReturnsIt()
    {
        Guard.AgainstNegativeOrZero(5, "param").Should().Be(5);
    }

    [Theory]
    [InlineData(-0.0001)]
    [InlineData(1.0001)]
    public void AgainstOutOfRange_OutsideBounds_Throws(double value)
    {
        Action act = () => Guard.AgainstOutOfRange((decimal)value, 0m, 1m, "param");

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(0.5)]
    public void AgainstOutOfRange_AtOrWithinBounds_Succeeds(double value)
    {
        decimal decimalValue = (decimal)value;

        Guard.AgainstOutOfRange(decimalValue, 0m, 1m, "param").Should().Be(decimalValue);
    }
}
