using TradingBot.Domain.Exchange;

namespace TradingBot.Domain.Tests.Exchange;

public sealed class PriceFilterTests
{
    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        PriceFilter filter = PriceFilter.Create(0.01m, 1000m, 0.01m);

        filter.MinPrice.Should().Be(0.01m);
        filter.MaxPrice.Should().Be(1000m);
        filter.TickSize.Should().Be(0.01m);
    }

    [Fact]
    public void Create_WithNegativeMinPrice_Throws()
    {
        Action act = () => PriceFilter.Create(-1m, 1000m, 0.01m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithMaxPriceBelowMinPrice_Throws()
    {
        Action act = () => PriceFilter.Create(100m, 50m, 0.01m);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithZeroMaxPrice_IsAllowedAsUnbounded()
    {
        PriceFilter filter = PriceFilter.Create(0.01m, 0m, 0.01m);

        filter.IsPriceValid(1_000_000m).Should().BeTrue();
    }

    [Theory]
    [InlineData(0.005)]
    [InlineData(1000.01)]
    public void IsPriceValid_OutsideRange_ReturnsFalse(decimal price)
    {
        PriceFilter filter = PriceFilter.Create(0.01m, 1000m, 0.01m);

        filter.IsPriceValid(price).Should().BeFalse();
    }

    [Fact]
    public void IsPriceValid_OnTickIncrement_ReturnsTrue()
    {
        PriceFilter filter = PriceFilter.Create(0.01m, 1000m, 0.01m);

        filter.IsPriceValid(50.03m).Should().BeTrue();
    }

    [Fact]
    public void IsPriceValid_OffTickIncrement_ReturnsFalse()
    {
        PriceFilter filter = PriceFilter.Create(0.01m, 1000m, 0.01m);

        filter.IsPriceValid(50.005m).Should().BeFalse();
    }

    [Fact]
    public void IsPriceValid_WithZeroTickSize_IgnoresIncrementCheck()
    {
        PriceFilter filter = PriceFilter.Create(0.01m, 1000m, 0m);

        filter.IsPriceValid(50.123456m).Should().BeTrue();
    }
}
