using TradingBot.Domain.Candles;
using TradingBot.Domain.Indicators;

namespace TradingBot.Domain.Tests.Indicators;

public sealed class VolumeWeightedAveragePriceTests
{
    [Fact]
    public void Calculate_KnownSeries_ComputesExpectedCumulativeAverage()
    {
        // Flat candles (H=L=C) make typical price equal the close, so VWAP is a plain
        // volume-weighted average of the closes: (10*2 + 20*1)/(2+1) = 40/3 for the second point.
        List<Candle> candles = CandleFixture.FromClosesWithVolume([(10m, 2m), (20m, 1m)]);

        IReadOnlyList<IndicatorPoint> result = VolumeWeightedAveragePrice.Calculate(candles);

        result.Should().HaveCount(2);
        result[0].Value.Should().Be(10m);
        result[1].Value.Should().Be(40m / 3m);
    }

    [Fact]
    public void Calculate_LeadingZeroVolumeCandles_AreSkipped()
    {
        List<Candle> candles = CandleFixture.FromClosesWithVolume([(10m, 0m), (10m, 0m), (20m, 1m)]);

        IReadOnlyList<IndicatorPoint> result = VolumeWeightedAveragePrice.Calculate(candles);

        result.Should().ContainSingle();
        result[0].Timestamp.Should().Be(candles[2].CloseTimeUtc);
    }

    [Fact]
    public void Calculate_AllZeroVolume_ReturnsEmpty()
    {
        List<Candle> candles = CandleFixture.FromClosesWithVolume([(10m, 0m), (20m, 0m)]);

        IReadOnlyList<IndicatorPoint> result = VolumeWeightedAveragePrice.Calculate(candles);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_WithEmptyCandles_ReturnsEmpty()
    {
        IReadOnlyList<IndicatorPoint> result = VolumeWeightedAveragePrice.Calculate([]);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_WithNullCandles_Throws()
    {
        Action act = () => VolumeWeightedAveragePrice.Calculate(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
