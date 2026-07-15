using TradingBot.Domain.Futures;
using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Futures;

public sealed class FuturesPositionTests
{
    private static readonly Instant Now = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    [Fact]
    public void Create_LongPosition_PopulatesFields()
    {
        FuturesPosition position = FuturesPosition.Create(
            BtcUsdt, PositionSide.Long, MarginType.Isolated, 10, 50_000m, 0.5m, 125.5m, 2_500m, Now);

        position.Symbol.Should().Be(BtcUsdt);
        position.PositionSide.Should().Be(PositionSide.Long);
        position.MarginType.Should().Be(MarginType.Isolated);
        position.Leverage.Should().Be(10);
        position.PositionAmt.Should().Be(0.5m);
        position.IsFlat.Should().BeFalse();
    }

    [Fact]
    public void Create_OneWayModeSentinel_NullPositionSide_Succeeds()
    {
        FuturesPosition position = FuturesPosition.Create(
            BtcUsdt, null, MarginType.Isolated, 10, 50_000m, -0.5m, -80m, 2_500m, Now);

        position.PositionSide.Should().BeNull();
        position.PositionAmt.Should().Be(-0.5m, "a negative signed amount is the actual direction under one-way mode");
    }

    [Fact]
    public void IsFlat_ZeroPositionAmt_IsTrue()
    {
        FuturesPosition position = FuturesPosition.Create(
            BtcUsdt, null, MarginType.Isolated, 20, 0m, 0m, 0m, 0m, Now);

        position.IsFlat.Should().BeTrue();
    }

    [Fact]
    public void Create_NegativeUnrealizedProfit_Succeeds()
    {
        FuturesPosition position = FuturesPosition.Create(
            BtcUsdt, PositionSide.Short, MarginType.Cross, 5, 50_000m, -1m, -500m, 0m, Now);

        position.UnrealizedProfit.Should().Be(-500m);
    }

    [Fact]
    public void Create_ZeroLeverage_Throws()
    {
        Action act = () => FuturesPosition.Create(BtcUsdt, null, MarginType.Isolated, 0, 50_000m, 0m, 0m, 0m, Now);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_NegativeEntryPrice_Throws()
    {
        Action act = () => FuturesPosition.Create(BtcUsdt, null, MarginType.Isolated, 10, -1m, 0m, 0m, 0m, Now);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_NegativeIsolatedMargin_Throws()
    {
        Action act = () => FuturesPosition.Create(BtcUsdt, null, MarginType.Isolated, 10, 50_000m, 0m, 0m, -1m, Now);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
