using TradingBot.Domain.Candles;
using TradingBot.Domain.Indicators;

namespace TradingBot.Domain.Tests.Indicators;

public sealed class PriceSeriesTests
{
    [Fact]
    public void Close_ReturnsOnePointPerCandleWithItsClosingPrice()
    {
        List<Candle> candles = CandleFixture.FromCloses([10m, 20m, 30m]);

        List<IndicatorPoint> result = PriceSeries.Close(candles);

        result.Should().HaveCount(3);
        result.Select(p => p.Value).Should().Equal(10m, 20m, 30m);
    }

    [Fact]
    public void TypicalPrice_IsTheAverageOfHighLowClose()
    {
        Candle candle = CandleFixture.MakeCandle(0, open: 10m, high: 12m, low: 8m, close: 10m);

        List<IndicatorPoint> result = PriceSeries.TypicalPrice([candle]);

        result.Should().ContainSingle();
        result[0].Value.Should().Be(10m); // (12+8+10)/3
    }

    [Fact]
    public void TrueRange_FirstCandle_IsItsOwnHighLowRange()
    {
        Candle candle = CandleFixture.MakeCandle(0, open: 10m, high: 15m, low: 5m, close: 12m);

        List<IndicatorPoint> result = PriceSeries.TrueRange([candle]);

        result.Should().ContainSingle();
        result[0].Value.Should().Be(10m); // 15-5
    }

    [Fact]
    public void TrueRange_SubsequentCandle_UsesTheGreatestOfRangeAndGapsAgainstPreviousClose()
    {
        // Previous close (12) gaps far below the current bar's low (20), so the true range must
        // capture that gap rather than just the bar's own 5-point range.
        List<Candle> candles =
        [
            CandleFixture.MakeCandle(0, open: 10m, high: 13m, low: 9m, close: 12m),
            CandleFixture.MakeCandle(1, open: 20m, high: 25m, low: 20m, close: 22m),
        ];

        List<IndicatorPoint> result = PriceSeries.TrueRange(candles);

        result.Should().HaveCount(2);
        result[1].Value.Should().Be(13m); // max(25-20=5, |25-12|=13, |20-12|=8) = 13
    }
}
