using TradingBot.Domain.Futures;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Futures;

public sealed class FuturesAccountSnapshotTests
{
    private static readonly Instant Now = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    private static FuturesPosition FlatPosition() =>
        FuturesPosition.Create(BtcUsdt, null, MarginType.Isolated, 10, 0m, 0m, 0m, 0m, Now);

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        FuturesAccountSnapshot snapshot = FuturesAccountSnapshot.Create(
            true, 10_000m, 10_050m, 50m, 25m, 9_500m, [FlatPosition()], Now);

        snapshot.CanTrade.Should().BeTrue();
        snapshot.TotalWalletBalance.Should().Be(10_000m);
        snapshot.TotalMarginBalance.Should().Be(10_050m);
        snapshot.TotalUnrealizedProfit.Should().Be(50m);
        snapshot.Positions.Should().ContainSingle();
    }

    [Fact]
    public void Create_NegativeTotalUnrealizedProfit_Succeeds()
    {
        FuturesAccountSnapshot snapshot = FuturesAccountSnapshot.Create(
            true, 10_000m, 9_500m, -500m, 25m, 9_000m, [], Now);

        snapshot.TotalUnrealizedProfit.Should().Be(-500m);
    }

    [Fact]
    public void Create_NegativeTotalWalletBalance_Throws()
    {
        Action act = () => FuturesAccountSnapshot.Create(true, -1m, 0m, 0m, 0m, 0m, [], Now);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_NegativeTotalMaintMargin_Throws()
    {
        Action act = () => FuturesAccountSnapshot.Create(true, 10_000m, 10_000m, 0m, -1m, 0m, [], Now);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_NullPositions_Throws()
    {
        Action act = () => FuturesAccountSnapshot.Create(true, 10_000m, 10_000m, 0m, 0m, 0m, null!, Now);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Create_EmptyPositions_Succeeds()
    {
        FuturesAccountSnapshot snapshot = FuturesAccountSnapshot.Create(true, 10_000m, 10_000m, 0m, 0m, 10_000m, [], Now);

        snapshot.Positions.Should().BeEmpty();
    }
}
