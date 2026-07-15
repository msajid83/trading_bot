using TradingBot.Domain.Futures;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Futures;

public sealed class FuturesOrderRequestTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        FuturesOrderRequest request = FuturesOrderRequest.Create(
            BtcUsdt, TradeSide.Buy, Quantity.Create(0.1m), 10, MarginType.Isolated, reduceOnly: false,
            referencePrice: 50_000m, expectedGrossEdgeBasisPoints: 15m, expectedHoldingPeriods: 3);

        request.Symbol.Should().Be(BtcUsdt);
        request.Leverage.Should().Be(10);
        request.ReduceOnly.Should().BeFalse();
        request.ExpectedGrossEdgeBasisPoints.Should().Be(15m);
    }

    [Fact]
    public void Create_ReduceOnlyWithoutExpectedEdge_Succeeds()
    {
        FuturesOrderRequest request = FuturesOrderRequest.Create(
            BtcUsdt, TradeSide.Sell, Quantity.Create(0.1m), 10, MarginType.Isolated, reduceOnly: true,
            referencePrice: 50_000m, expectedGrossEdgeBasisPoints: null, expectedHoldingPeriods: 1);

        request.ExpectedGrossEdgeBasisPoints.Should().BeNull();
    }

    [Fact]
    public void Create_ZeroLeverage_Throws()
    {
        Action act = () => FuturesOrderRequest.Create(
            BtcUsdt, TradeSide.Buy, Quantity.Create(0.1m), 0, MarginType.Isolated, false, 50_000m, 10m, 1);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_ZeroReferencePrice_Throws()
    {
        Action act = () => FuturesOrderRequest.Create(
            BtcUsdt, TradeSide.Buy, Quantity.Create(0.1m), 10, MarginType.Isolated, false, 0m, 10m, 1);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_ZeroExpectedHoldingPeriods_Throws()
    {
        Action act = () => FuturesOrderRequest.Create(
            BtcUsdt, TradeSide.Buy, Quantity.Create(0.1m), 10, MarginType.Isolated, false, 50_000m, 10m, 0);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
