using TradingBot.Domain.Candles;
using TradingBot.Domain.Indicators;

namespace TradingBot.Domain.Tests.Indicators;

public sealed class KeltnerChannelTests
{
    [Fact]
    public void Calculate_ConstantRangeCandles_BandsAreASymmetricOffsetFromTheMiddle()
    {
        List<Candle> candles = Enumerable.Range(0, 8).Select(i => CandleFixture.MakeCandle(i, 8m, 10m, 6m, 8m)).ToList();

        IReadOnlyList<KeltnerChannelPoint> result = KeltnerChannel.Calculate(candles, emaPeriod: 3, atrPeriod: 3, atrMultiplier: 2m);

        result.Should().NotBeEmpty();
        result.Should().OnlyContain(p => p.UpperBand - p.MiddleLine == p.MiddleLine - p.LowerBand);
    }

    [Fact]
    public void Calculate_UpperBandIsNeverBelowTheLowerBand()
    {
        List<Candle> candles = Enumerable.Range(0, 10)
            .Select(i => CandleFixture.MakeCandle(i, 10m, 10m + (i % 3) + 1, 10m - (i % 2) - 1, 10m))
            .ToList();

        IReadOnlyList<KeltnerChannelPoint> result = KeltnerChannel.Calculate(candles, emaPeriod: 3, atrPeriod: 3, atrMultiplier: 2m);

        result.Should().NotBeEmpty();
        result.Should().OnlyContain(p => p.UpperBand >= p.MiddleLine && p.MiddleLine >= p.LowerBand);
    }

    [Fact]
    public void Calculate_OnlyEmitsPointsWhereBothEmaAndAtrAreAvailable()
    {
        // atrPeriod (5) warms up later than emaPeriod (3), so output must start at the later of
        // the two, not the earlier.
        List<Candle> candles = Enumerable.Range(0, 8).Select(i => CandleFixture.MakeCandle(i, 8m, 10m, 6m, 8m)).ToList();

        IReadOnlyList<KeltnerChannelPoint> result = KeltnerChannel.Calculate(candles, emaPeriod: 3, atrPeriod: 5, atrMultiplier: 2m);
        IReadOnlyList<IndicatorPoint> atr = AverageTrueRange.Calculate(candles, period: 5);

        result.Should().HaveCount(atr.Count);
        result[0].Timestamp.Should().Be(atr[0].Timestamp);
    }

    [Fact]
    public void Calculate_WithNullCandles_Throws()
    {
        Action act = () => KeltnerChannel.Calculate(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(20, 0)]
    public void Calculate_WithNonPositivePeriod_Throws(int emaPeriod, int atrPeriod)
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        Action act = () => KeltnerChannel.Calculate(candles, emaPeriod, atrPeriod);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
