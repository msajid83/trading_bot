using TradingBot.Domain.Candles;
using TradingBot.Domain.Indicators;

namespace TradingBot.Domain.Tests.Indicators;

public sealed class DonchianChannelTests
{
    [Fact]
    public void Calculate_KnownSeries_ComputesExpectedChannel()
    {
        List<Candle> candles =
        [
            CandleFixture.MakeCandle(0, 10m, 12m, 8m, 10m),
            CandleFixture.MakeCandle(1, 10m, 15m, 9m, 11m),
            CandleFixture.MakeCandle(2, 11m, 11m, 5m, 10m),
        ];

        IReadOnlyList<DonchianChannelPoint> result = DonchianChannel.Calculate(candles, period: 3);

        result.Should().ContainSingle();
        result[0].UpperChannel.Should().Be(15m);
        result[0].LowerChannel.Should().Be(5m);
        result[0].MiddleChannel.Should().Be(10m);
    }

    [Fact]
    public void Calculate_WithFewerCandlesThanPeriod_ReturnsEmpty()
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m]);

        IReadOnlyList<DonchianChannelPoint> result = DonchianChannel.Calculate(candles, period: 20);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_WithNullCandles_Throws()
    {
        Action act = () => DonchianChannel.Calculate(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Calculate_WithNonPositivePeriod_Throws(int period)
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        Action act = () => DonchianChannel.Calculate(candles, period);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
