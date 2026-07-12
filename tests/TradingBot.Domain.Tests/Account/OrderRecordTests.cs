using TradingBot.Domain.Account;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Account;

public sealed class OrderRecordTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static OrderRecord CreateSut(decimal originalQuantity = 1m, decimal executedQuantity = 0.5m, string clientOrderId = "abc123") =>
        OrderRecord.Create(
            Symbol.Create("BTCUSDT"), 12345, clientOrderId, TradeSide.Buy, ExchangeOrderType.Create("LIMIT"),
            ExchangeOrderStatus.Create("PARTIALLY_FILLED"), 50000m, originalQuantity, executedQuantity, Now(), Now());

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        OrderRecord order = CreateSut();

        order.ExchangeOrderId.Should().Be(12345);
        order.ClientOrderId.Should().Be("abc123");
        order.Side.Should().Be(TradeSide.Buy);
    }

    [Fact]
    public void Create_WithExecutedExceedingOriginal_Throws()
    {
        Action act = () => CreateSut(originalQuantity: 1m, executedQuantity: 2m);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithExecutedEqualToOriginal_Succeeds()
    {
        OrderRecord order = CreateSut(originalQuantity: 1m, executedQuantity: 1m);

        order.ExecutedQuantity.Should().Be(order.OriginalQuantity);
    }

    [Fact]
    public void Create_WithBlankClientOrderId_Throws()
    {
        Action act = () => CreateSut(clientOrderId: " ");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithClientOrderIdFromAnotherTool_IsAcceptedAsIs()
    {
        // Deliberately not forced through ValueObjects.ClientOrderId's construction rules — this
        // is exchange-reported data, not something this platform is minting.
        OrderRecord order = CreateSut(clientOrderId: "some-other-tools-format-!!");

        order.ClientOrderId.Should().Be("some-other-tools-format-!!");
    }
}
