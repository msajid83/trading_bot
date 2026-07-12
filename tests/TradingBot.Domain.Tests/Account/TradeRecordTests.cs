using TradingBot.Domain.Account;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Account;

public sealed class TradeRecordTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        TradeRecord trade = TradeRecord.Create(
            Symbol.Create("BTCUSDT"), 999, 12345, 50000m, 0.1m, 0.0001m, Asset.Create("BNB"), true, false, Now());

        trade.TradeId.Should().Be(999);
        trade.OrderId.Should().Be(12345);
        trade.IsBuyer.Should().BeTrue();
        trade.IsMaker.Should().BeFalse();
    }

    [Fact]
    public void Create_WithZeroPrice_Throws()
    {
        Action act = () => TradeRecord.Create(
            Symbol.Create("BTCUSDT"), 1, 1, 0m, 0.1m, 0m, Asset.Create("BNB"), true, false, Now());

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithNegativeCommission_Throws()
    {
        Action act = () => TradeRecord.Create(
            Symbol.Create("BTCUSDT"), 1, 1, 50000m, 0.1m, -1m, Asset.Create("BNB"), true, false, Now());

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithZeroCommission_IsAllowed()
    {
        TradeRecord trade = TradeRecord.Create(
            Symbol.Create("BTCUSDT"), 1, 1, 50000m, 0.1m, 0m, Asset.Create("BNB"), true, false, Now());

        trade.Commission.Should().Be(0m);
    }
}
