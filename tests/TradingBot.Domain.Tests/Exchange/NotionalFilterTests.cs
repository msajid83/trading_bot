using TradingBot.Domain.Exchange;

namespace TradingBot.Domain.Tests.Exchange;

public sealed class NotionalFilterTests
{
    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        NotionalFilter filter = NotionalFilter.Create(5m, 9_000_000m, true, false);

        filter.MinNotional.Should().Be(5m);
        filter.MaxNotional.Should().Be(9_000_000m);
        filter.ApplyMinToMarket.Should().BeTrue();
        filter.ApplyMaxToMarket.Should().BeFalse();
    }

    [Fact]
    public void Create_WithMaxBelowMin_Throws()
    {
        Action act = () => NotionalFilter.Create(100m, 50m, true, true);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithZeroMaxNotional_IsAllowedAsUnbounded()
    {
        NotionalFilter filter = NotionalFilter.Create(5m, 0m, true, false);

        filter.IsNotionalValid(1_000_000m).Should().BeTrue();
    }

    [Fact]
    public void IsNotionalValid_BelowMin_ReturnsFalse()
    {
        NotionalFilter filter = NotionalFilter.Create(5m, 0m, true, false);

        filter.IsNotionalValid(4.99m).Should().BeFalse();
    }

    [Fact]
    public void IsNotionalValid_AboveMax_ReturnsFalse()
    {
        NotionalFilter filter = NotionalFilter.Create(5m, 1000m, true, true);

        filter.IsNotionalValid(1000.01m).Should().BeFalse();
    }

    [Fact]
    public void IsNotionalValid_WithinRange_ReturnsTrue()
    {
        NotionalFilter filter = NotionalFilter.Create(5m, 1000m, true, true);

        filter.IsNotionalValid(500m).Should().BeTrue();
    }
}
