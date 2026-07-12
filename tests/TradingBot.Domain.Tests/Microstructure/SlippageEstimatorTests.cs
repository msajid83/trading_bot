using TradingBot.Domain.MarketData;
using TradingBot.Domain.Microstructure;

namespace TradingBot.Domain.Tests.Microstructure;

public sealed class SlippageEstimatorTests
{
    [Fact]
    public void Estimate_SufficientDepth_ComputesExpectedAveragePriceAndSlippage()
    {
        List<OrderBookLevel> asks =
        [
            OrderBookLevel.Create(100m, 5m),
            OrderBookLevel.Create(101m, 5m),
            OrderBookLevel.Create(102m, 5m),
        ];

        SlippageEstimate result = SlippageEstimator.Estimate(asks, quantity: 8m);

        result.IsFullyFilled.Should().BeTrue();
        result.FilledQuantity.Should().Be(8m);
        result.AverageExecutionPrice.Should().Be(100.375m); // (5*100 + 3*101) / 8
        result.SlippageBasisPoints.Should().Be(37.5m);       // |100.375-100|/100*10000
    }

    [Fact]
    public void Estimate_InsufficientDepth_ReportsAPartialFill()
    {
        List<OrderBookLevel> asks = [OrderBookLevel.Create(100m, 3m), OrderBookLevel.Create(101m, 2m)];

        SlippageEstimate result = SlippageEstimator.Estimate(asks, quantity: 10m);

        result.IsFullyFilled.Should().BeFalse();
        result.FilledQuantity.Should().Be(5m);
        result.RequestedQuantity.Should().Be(10m);
    }

    [Fact]
    public void Estimate_EmptyLevels_ReportsAnUnfilledZeroResult()
    {
        SlippageEstimate result = SlippageEstimator.Estimate([], quantity: 5m);

        result.IsFullyFilled.Should().BeFalse();
        result.FilledQuantity.Should().Be(0m);
    }

    [Fact]
    public void Estimate_WithNullLevels_Throws()
    {
        Action act = () => SlippageEstimator.Estimate(null!, quantity: 1m);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Estimate_WithNonPositiveQuantity_Throws(decimal quantity)
    {
        List<OrderBookLevel> asks = [OrderBookLevel.Create(100m, 5m)];

        Action act = () => SlippageEstimator.Estimate(asks, quantity);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
