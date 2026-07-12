using TradingBot.Domain.Account;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Account;

public sealed class OrderUpdateEventTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static OrderUpdateEvent CreateSut(Asset? commissionAsset = null, string executionType = "TRADE") =>
        OrderUpdateEvent.Create(
            Now(), Symbol.Create("BTCUSDT"), "clientOrder1", TradeSide.Buy, ExchangeOrderType.Create("LIMIT"),
            ExchangeOrderStatus.Create("PARTIALLY_FILLED"), executionType, 50000m, 1m, 0.1m, 0.1m, 50000m,
            12345, 0.0001m, commissionAsset, Now());

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        OrderUpdateEvent update = CreateSut();

        update.OrderId.Should().Be(12345);
        update.ExecutionType.Should().Be("TRADE");
        update.CommissionAsset.Should().BeNull();
    }

    [Fact]
    public void Create_WithCommissionAsset_PopulatesIt()
    {
        OrderUpdateEvent update = CreateSut(commissionAsset: Asset.Create("BNB"));

        update.CommissionAsset.Should().Be(Asset.Create("BNB"));
    }

    [Fact]
    public void Create_WithBlankClientOrderId_Throws()
    {
        Action act = () => OrderUpdateEvent.Create(
            Now(), Symbol.Create("BTCUSDT"), " ", TradeSide.Buy, ExchangeOrderType.Create("LIMIT"),
            ExchangeOrderStatus.Create("NEW"), "NEW", 50000m, 1m, 0m, 0m, 0m, 1, 0m, null, Now());

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithBlankExecutionType_Throws()
    {
        Action act = () => CreateSut(executionType: "");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithNegativeCommissionAmount_Throws()
    {
        Action act = () => OrderUpdateEvent.Create(
            Now(), Symbol.Create("BTCUSDT"), "c1", TradeSide.Buy, ExchangeOrderType.Create("LIMIT"),
            ExchangeOrderStatus.Create("NEW"), "NEW", 50000m, 1m, 0m, 0m, 0m, 1, -1m, null, Now());

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
