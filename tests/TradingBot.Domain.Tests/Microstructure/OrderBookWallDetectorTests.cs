using TradingBot.Domain.MarketData;
using TradingBot.Domain.Microstructure;

namespace TradingBot.Domain.Tests.Microstructure;

public sealed class OrderBookWallDetectorTests
{
    [Fact]
    public void Detect_OutlierLevel_IsFlaggedAsAWall()
    {
        List<OrderBookLevel> bids =
        [
            OrderBookLevel.Create(100m, 1m),
            OrderBookLevel.Create(99m, 1m),
            OrderBookLevel.Create(98m, 1m),
            OrderBookLevel.Create(97m, 10m), // 10x the average of the other three (1) -> a wall
        ];

        IReadOnlyList<OrderBookWall> result = OrderBookWallDetector.Detect(bids, OrderBookSide.Bid, sizeMultiplier: 3m);

        OrderBookWall wall = result.Should().ContainSingle().Subject;
        wall.Price.Should().Be(97m);
        wall.Quantity.Should().Be(10m);
        wall.Side.Should().Be(OrderBookSide.Bid);
        wall.DistanceFromBestPrice.Should().Be(3m);
    }

    [Fact]
    public void Detect_UniformLevels_FindsNoWalls()
    {
        List<OrderBookLevel> bids = [OrderBookLevel.Create(100m, 5m), OrderBookLevel.Create(99m, 5m), OrderBookLevel.Create(98m, 5m)];

        IReadOnlyList<OrderBookWall> result = OrderBookWallDetector.Detect(bids, OrderBookSide.Bid);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Detect_FewerThanTwoLevels_ReturnsEmpty()
    {
        List<OrderBookLevel> bids = [OrderBookLevel.Create(100m, 100m)];

        IReadOnlyList<OrderBookWall> result = OrderBookWallDetector.Detect(bids, OrderBookSide.Bid);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Detect_WithNullLevels_Throws()
    {
        Action act = () => OrderBookWallDetector.Detect(null!, OrderBookSide.Bid);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Detect_WithNonPositiveSizeMultiplier_Throws()
    {
        List<OrderBookLevel> bids = [OrderBookLevel.Create(100m, 1m), OrderBookLevel.Create(99m, 1m)];

        Action act = () => OrderBookWallDetector.Detect(bids, OrderBookSide.Bid, sizeMultiplier: 0m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
