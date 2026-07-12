using System.Text.Json;
using TradingBot.Domain.Account;
using TradingBot.Domain.Trading;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>Deterministic unit tests against hand-crafted payloads matching Binance's documented
/// user-data-stream wire shapes — see <see cref="BinanceMarketDataMessageParserTests"/> for why
/// this project prefers hand-crafted fixtures over relying on a live feed for field-mapping
/// coverage.</summary>
public sealed class BinanceUserDataMessageParserTests
{
    [Fact]
    public void TryParse_OutboundAccountPosition_MapsBalancesAndTimes()
    {
        string message = """
            {"e":"outboundAccountPosition","E":1564034571105,"u":1564034571073,
             "B":[{"a":"ETH","f":"10000.000000","l":"0.000000"},{"a":"BTC","f":"1.000000","l":"0.500000"}]}
            """;

        UserDataEvent? result = BinanceUserDataMessageParser.TryParse(message);

        AccountUpdateEvent update = result.Should().BeOfType<AccountUpdateEvent>().Subject;
        update.Balances.Should().HaveCount(2);
        update.Balances.Should().Contain(b => b.Asset.Value == "BTC" && b.Free == 1.000000m && b.Locked == 0.500000m);
        update.EventTimeUtc.Value.Should().Be(DateTimeOffset.FromUnixTimeMilliseconds(1564034571105));
    }

    [Fact]
    public void TryParse_ExecutionReport_MapsAllFields()
    {
        string message = """
            {"e":"executionReport","E":1499405658658,"s":"ETHBTC","c":"mUvoqJxFIILMdfAW5iGSOW","S":"BUY","o":"LIMIT",
             "f":"GTC","q":"1.00000000","p":"0.10264410","P":"0.00000000","F":"0.00000000","g":-1,"C":"","x":"TRADE",
             "X":"PARTIALLY_FILLED","r":"NONE","i":4293153,"l":"0.50000000","z":"0.50000000","L":"0.10264410",
             "n":"0.00025661","N":"BNB","T":1499405658657,"t":77517,"I":8641984,"w":true,"m":false,"M":true}
            """;

        UserDataEvent? result = BinanceUserDataMessageParser.TryParse(message);

        OrderUpdateEvent update = result.Should().BeOfType<OrderUpdateEvent>().Subject;
        update.Symbol.Value.Should().Be("ETHBTC");
        update.ClientOrderId.Should().Be("mUvoqJxFIILMdfAW5iGSOW");
        update.Side.Should().Be(TradeSide.Buy);
        update.OrderId.Should().Be(4293153);
        update.Status.Should().Be(ExchangeOrderStatus.Create("PARTIALLY_FILLED"));
        update.ExecutionType.Should().Be("TRADE");
        update.LastExecutedQuantity.Should().Be(0.50000000m);
        update.CommissionAsset!.Value.Value.Should().Be("BNB");
    }

    [Fact]
    public void TryParse_ExecutionReportWithNullCommissionAsset_MapsToNull()
    {
        string message = """
            {"e":"executionReport","E":1499405658658,"s":"ETHBTC","c":"order1","S":"SELL","o":"MARKET",
             "f":"GTC","q":"1.00000000","p":"0.00000000","P":"0.00000000","F":"0.00000000","g":-1,"C":"","x":"NEW",
             "X":"NEW","r":"NONE","i":1,"l":"0.00000000","z":"0.00000000","L":"0.00000000",
             "n":"0","N":null,"T":1499405658657,"t":-1,"I":1,"w":true,"m":false,"M":false}
            """;

        UserDataEvent? result = BinanceUserDataMessageParser.TryParse(message);

        OrderUpdateEvent update = result.Should().BeOfType<OrderUpdateEvent>().Subject;
        update.Side.Should().Be(TradeSide.Sell);
        update.CommissionAsset.Should().BeNull();
    }

    [Fact]
    public void TryParse_BalanceUpdate_MapsSignedDelta()
    {
        string message = """{"e":"balanceUpdate","E":1573200697110,"a":"BTC","d":"-100.00000000","T":1573200697068}""";

        UserDataEvent? result = BinanceUserDataMessageParser.TryParse(message);

        BalanceUpdateEvent update = result.Should().BeOfType<BalanceUpdateEvent>().Subject;
        update.Asset.Value.Should().Be("BTC");
        update.Delta.Should().Be(-100.00000000m);
    }

    [Fact]
    public void TryParse_UnrecognizedEventType_ReturnsNull()
    {
        string message = """{"e":"someFutureEventType","E":123}""";

        BinanceUserDataMessageParser.TryParse(message).Should().BeNull();
    }

    [Fact]
    public void TryParse_MissingEventTypeField_ReturnsNull()
    {
        string message = """{"E":123}""";

        BinanceUserDataMessageParser.TryParse(message).Should().BeNull();
    }

    [Fact]
    public void TryParse_InvalidJson_ThrowsJsonException()
    {
        Action act = () => BinanceUserDataMessageParser.TryParse("not json");

        act.Should().Throw<JsonException>();
    }

    [Fact]
    public void TryParse_ExecutionReportMissingRequiredField_Throws()
    {
        string message = """{"e":"executionReport","E":1}""";

        Action act = () => BinanceUserDataMessageParser.TryParse(message);

        act.Should().Throw<Exception>();
    }
}
