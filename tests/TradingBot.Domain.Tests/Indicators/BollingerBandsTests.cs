using TradingBot.Domain.Candles;
using TradingBot.Domain.Indicators;

namespace TradingBot.Domain.Tests.Indicators;

public sealed class BollingerBandsTests
{
    [Fact]
    public void Calculate_KnownSeriesWithAPerfectSquareVariance_ComputesExpectedBands()
    {
        // closes=[1,5]: mean=3, deviations=[-2,2], squared=[4,4], population variance=4 -> stddev
        // exactly 2, so the bands are hand-verifiable without floating-point tolerance.
        List<Candle> candles = CandleFixture.FromCloses([1m, 5m]);

        IReadOnlyList<BollingerBandsPoint> result = BollingerBands.Calculate(candles, period: 2, standardDeviations: 2m);

        result.Should().ContainSingle();
        result[0].MiddleBand.Should().Be(3m);
        result[0].UpperBand.Should().BeApproximately(7m, 0.0000001m);
        result[0].LowerBand.Should().BeApproximately(-1m, 0.0000001m);
    }

    [Fact]
    public void Calculate_ConstantClosePrice_BandsCollapseToTheMean()
    {
        List<Candle> candles = CandleFixture.FromCloses(Enumerable.Repeat(10m, 5).ToList());

        IReadOnlyList<BollingerBandsPoint> result = BollingerBands.Calculate(candles, period: 3, standardDeviations: 2m);

        result.Should().NotBeEmpty();
        result.Should().OnlyContain(p => p.UpperBand == 10m && p.MiddleBand == 10m && p.LowerBand == 10m);
    }

    [Fact]
    public void Calculate_MiddleBandMatchesTheSimpleMovingAverage()
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 3m, 2m, 5m, 4m, 6m]);

        IReadOnlyList<BollingerBandsPoint> bollinger = BollingerBands.Calculate(candles, period: 3, standardDeviations: 2m);
        IReadOnlyList<IndicatorPoint> sma = SimpleMovingAverage.Calculate(candles, period: 3);

        bollinger.Select(p => p.MiddleBand).Should().Equal(sma.Select(p => p.Value));
    }

    [Fact]
    public void Calculate_UpperBandIsNeverBelowTheLowerBand()
    {
        List<Candle> candles = CandleFixture.FromCloses([10m, 12m, 9m, 15m, 8m, 20m, 5m, 25m]);

        IReadOnlyList<BollingerBandsPoint> result = BollingerBands.Calculate(candles, period: 3, standardDeviations: 2m);

        result.Should().NotBeEmpty();
        result.Should().OnlyContain(p => p.UpperBand >= p.MiddleBand && p.MiddleBand >= p.LowerBand);
    }

    [Fact]
    public void Calculate_WithFewerCandlesThanPeriod_ReturnsEmpty()
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m]);

        IReadOnlyList<BollingerBandsPoint> result = BollingerBands.Calculate(candles, period: 20);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_WithNullCandles_Throws()
    {
        Action act = () => BollingerBands.Calculate(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Calculate_WithNonPositivePeriod_Throws(int period)
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        Action act = () => BollingerBands.Calculate(candles, period);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Calculate_WithNegativeStandardDeviations_Throws()
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        Action act = () => BollingerBands.Calculate(candles, period: 3, standardDeviations: -1m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
