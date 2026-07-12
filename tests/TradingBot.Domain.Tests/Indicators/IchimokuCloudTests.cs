using TradingBot.Domain.Candles;
using TradingBot.Domain.Indicators;

namespace TradingBot.Domain.Tests.Indicators;

public sealed class IchimokuCloudTests
{
    [Fact]
    public void Calculate_KnownFlatSeries_AllLinesEqualTheFlatMidpoint()
    {
        List<Candle> candles = Enumerable.Range(0, 55).Select(i => CandleFixture.MakeCandle(i, 8m, 10m, 6m, 8m)).ToList();

        IReadOnlyList<IchimokuPoint> result = IchimokuCloud.Calculate(candles, conversionPeriod: 9, basePeriod: 26, leadingSpanBPeriod: 52);

        result.Should().NotBeEmpty();
        result.Should().OnlyContain(p =>
            p.TenkanSen == 8m && p.KijunSen == 8m && p.SenkouSpanA == 8m && p.SenkouSpanB == 8m && p.ChikouSpan == 8m);
    }

    [Fact]
    public void Calculate_ChikouSpanAlwaysEqualsThatBarsClose()
    {
        List<Candle> candles = Enumerable.Range(0, 55).Select(i => CandleFixture.MakeCandle(i, 8m, 10m + i, 6m, 8m + i)).ToList();

        IReadOnlyList<IchimokuPoint> result = IchimokuCloud.Calculate(candles, conversionPeriod: 9, basePeriod: 26, leadingSpanBPeriod: 52);

        result.Should().NotBeEmpty();
        for (int i = 0; i < result.Count; i++)
        {
            Candle matchingCandle = candles.Single(c => c.CloseTimeUtc.Value == result[i].Timestamp.Value);
            result[i].ChikouSpan.Should().Be(matchingCandle.Close);
        }
    }

    [Fact]
    public void Calculate_OutputStartsOnlyOnceTheLargestWindowIsAvailable()
    {
        List<Candle> candles = Enumerable.Range(0, 55).Select(i => CandleFixture.MakeCandle(i, 8m, 10m, 6m, 8m)).ToList();

        IReadOnlyList<IchimokuPoint> result = IchimokuCloud.Calculate(candles, conversionPeriod: 9, basePeriod: 26, leadingSpanBPeriod: 52);

        result.Should().HaveCount(55 - 52 + 1);
        result[0].Timestamp.Should().Be(candles[51].CloseTimeUtc);
    }

    [Fact]
    public void Calculate_WithFewerCandlesThanTheLeadingSpanBPeriod_ReturnsEmpty()
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        IReadOnlyList<IchimokuPoint> result = IchimokuCloud.Calculate(candles);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_WithNullCandles_Throws()
    {
        Action act = () => IchimokuCloud.Calculate(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0, 26, 52)]
    [InlineData(9, 0, 52)]
    [InlineData(9, 26, 0)]
    public void Calculate_WithNonPositivePeriod_Throws(int conversionPeriod, int basePeriod, int leadingSpanBPeriod)
    {
        List<Candle> candles = CandleFixture.FromCloses([1m, 2m, 3m]);

        Action act = () => IchimokuCloud.Calculate(candles, conversionPeriod, basePeriod, leadingSpanBPeriod);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
