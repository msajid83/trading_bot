using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.ValueObjects;

public sealed class PercentageTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(0.5)]
    public void Create_WithinBounds_Succeeds(double value)
    {
        Percentage.Create((decimal)value).Value.Should().Be((decimal)value);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    public void Create_OutOfBounds_Throws(double value)
    {
        Action act = () => Percentage.Create((decimal)value);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void FromPercent_ConvertsToFraction()
    {
        Percentage.FromPercent(25m).Value.Should().Be(0.25m);
    }
}
