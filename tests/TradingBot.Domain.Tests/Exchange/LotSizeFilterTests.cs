using TradingBot.Domain.Exchange;

namespace TradingBot.Domain.Tests.Exchange;

public sealed class LotSizeFilterTests
{
    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        LotSizeFilter filter = LotSizeFilter.Create(0.001m, 100m, 0.001m);

        filter.MinQty.Should().Be(0.001m);
        filter.MaxQty.Should().Be(100m);
        filter.StepSize.Should().Be(0.001m);
    }

    [Fact]
    public void Create_WithMaxQtyBelowMinQty_Throws()
    {
        Action act = () => LotSizeFilter.Create(10m, 1m, 0.001m);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithZeroMaxQty_IsAllowedAsUnbounded()
    {
        LotSizeFilter filter = LotSizeFilter.Create(0.001m, 0m, 0.001m);

        filter.IsQuantityValid(1_000_000m).Should().BeTrue();
    }

    [Fact]
    public void IsQuantityValid_BelowMin_ReturnsFalse()
    {
        LotSizeFilter filter = LotSizeFilter.Create(0.001m, 100m, 0.001m);

        filter.IsQuantityValid(0.0005m).Should().BeFalse();
    }

    [Fact]
    public void IsQuantityValid_OnStepIncrement_ReturnsTrue()
    {
        LotSizeFilter filter = LotSizeFilter.Create(0.001m, 100m, 0.001m);

        filter.IsQuantityValid(0.005m).Should().BeTrue();
    }

    [Fact]
    public void IsQuantityValid_OffStepIncrement_ReturnsFalse()
    {
        LotSizeFilter filter = LotSizeFilter.Create(0.001m, 100m, 0.001m);

        filter.IsQuantityValid(0.0015m).Should().BeFalse();
    }
}
