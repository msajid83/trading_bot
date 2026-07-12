using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.MarketData;

public sealed class KlineEventTests
{
    private static readonly DateTimeOffset Epoch = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static Instant At(int minutesFromEpoch) => Instant.FromUtc(Epoch.AddMinutes(minutesFromEpoch));

    private static KlineEvent CreateSut(
        decimal open = 100m, decimal high = 110m, decimal low = 90m, decimal close = 105m,
        Instant? openTime = null, Instant? closeTime = null, bool isClosed = false) =>
        KlineEvent.Create(
            Symbol.Create("BTCUSDT"), At(1), KlineInterval.OneMinute,
            openTime ?? At(0), closeTime ?? At(1), open, high, low, close, 10m, 500m, 20, isClosed);

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        KlineEvent kline = CreateSut(isClosed: true);

        kline.Interval.Should().Be(KlineInterval.OneMinute);
        kline.IsClosed.Should().BeTrue();
    }

    [Fact]
    public void Create_WithCloseTimeBeforeOpenTime_Throws()
    {
        Action act = () => CreateSut(openTime: At(5), closeTime: At(1));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithHighBelowLow_Throws()
    {
        Action act = () => CreateSut(high: 50m, low: 90m);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithZeroOpen_Throws()
    {
        Action act = () => CreateSut(open: 0m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_StillOpenKline_IsClosedIsFalse()
    {
        KlineEvent kline = CreateSut(isClosed: false);

        kline.IsClosed.Should().BeFalse();
    }
}
