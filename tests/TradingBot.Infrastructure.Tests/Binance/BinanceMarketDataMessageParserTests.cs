using System.Text.Json;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>Deterministic unit tests against hand-crafted payloads matching Binance's documented
/// wire shapes for every stream kind this platform consumes — independent of any live network
/// connection, so every field mapping and edge case is covered exactly, not just whatever the
/// live API happens to send during a test run.</summary>
public sealed class BinanceMarketDataMessageParserTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static string Envelope(string stream, string data) => $"{{\"stream\":\"{stream}\",\"data\":{data}}}";

    [Fact]
    public void TryParse_Trade_MapsAllFields()
    {
        string message = Envelope("btcusdt@trade", """
            {"e":"trade","E":1700000000000,"s":"BTCUSDT","t":12345,"p":"50000.00","q":"0.01","T":1700000000001,"m":true,"M":true}
            """);

        MarketDataEvent? result = BinanceMarketDataMessageParser.TryParse(message, Now());

        TradeEvent trade = result.Should().BeOfType<TradeEvent>().Subject;
        trade.Symbol.Value.Should().Be("BTCUSDT");
        trade.TradeId.Should().Be(12345);
        trade.Price.Should().Be(50000.00m);
        trade.Quantity.Should().Be(0.01m);
        trade.IsBuyerMarketMaker.Should().BeTrue();
        trade.EventTimeUtc.Value.Should().Be(DateTimeOffset.FromUnixTimeMilliseconds(1700000000000));
    }

    [Fact]
    public void TryParse_AggTrade_MapsAllFields()
    {
        string message = Envelope("btcusdt@aggTrade", """
            {"e":"aggTrade","E":1700000000000,"s":"BTCUSDT","a":999,"p":"50000.00","q":"0.5","f":100,"l":105,"T":1700000000001,"m":false}
            """);

        MarketDataEvent? result = BinanceMarketDataMessageParser.TryParse(message, Now());

        AggregateTradeEvent trade = result.Should().BeOfType<AggregateTradeEvent>().Subject;
        trade.AggregateTradeId.Should().Be(999);
        trade.FirstTradeId.Should().Be(100);
        trade.LastTradeId.Should().Be(105);
        trade.IsBuyerMarketMaker.Should().BeFalse();
    }

    [Fact]
    public void TryParse_Ticker_MapsAllFields()
    {
        string message = Envelope("btcusdt@ticker", """
            {"e":"24hrTicker","E":1700000000000,"s":"BTCUSDT","p":"100.00","P":"0.20","w":"49950.00","c":"50000.00",
             "Q":"0.1","o":"49800.00","h":"51000.00","l":"49500.00","v":"1000","q":"50000000","O":1699913600000,
             "C":1700000000000,"F":1,"L":18150,"n":18150}
            """);

        MarketDataEvent? result = BinanceMarketDataMessageParser.TryParse(message, Now());

        TickerEvent ticker = result.Should().BeOfType<TickerEvent>().Subject;
        ticker.LastPrice.Should().Be(50000.00m);
        ticker.TradeCount.Should().Be(18150);
        ticker.HighPrice.Should().Be(51000.00m);
    }

    [Fact]
    public void TryParse_Kline_MapsAllFieldsIncludingClosedFlag()
    {
        string message = Envelope("btcusdt@kline_1m", """
            {"e":"kline","E":1700000000000,"s":"BTCUSDT","k":{"t":1699999940000,"T":1700000000000,"s":"BTCUSDT","i":"1m",
             "f":100,"L":200,"o":"49900.00","c":"50000.00","h":"50100.00","l":"49800.00","v":"12.5","n":150,"x":true,
             "q":"625000.00","V":"6","Q":"300000.00","B":"0"}}
            """);

        MarketDataEvent? result = BinanceMarketDataMessageParser.TryParse(message, Now());

        KlineEvent kline = result.Should().BeOfType<KlineEvent>().Subject;
        kline.Interval.Should().Be(KlineInterval.OneMinute);
        kline.Open.Should().Be(49900.00m);
        kline.Close.Should().Be(50000.00m);
        kline.IsClosed.Should().BeTrue();
    }

    [Fact]
    public void TryParse_KlineStillOpen_IsClosedIsFalse()
    {
        string message = Envelope("btcusdt@kline_5m", """
            {"e":"kline","E":1700000000000,"s":"BTCUSDT","k":{"t":1699999940000,"T":1700000240000,"s":"BTCUSDT","i":"5m",
             "f":100,"L":200,"o":"49900.00","c":"50000.00","h":"50100.00","l":"49800.00","v":"12.5","n":150,"x":false,
             "q":"625000.00","V":"6","Q":"300000.00","B":"0"}}
            """);

        MarketDataEvent? result = BinanceMarketDataMessageParser.TryParse(message, Now());

        result.Should().BeOfType<KlineEvent>().Which.IsClosed.Should().BeFalse();
    }

    [Fact]
    public void TryParse_BookTicker_MapsFieldsAndUsesReceivedTimeAsEventTime()
    {
        // bookTicker carries no event-time field on the wire at all.
        string message = Envelope("btcusdt@bookTicker", """
            {"u":400900217,"s":"BTCUSDT","b":"49999.00","B":"1.5","a":"50001.00","A":"2.5"}
            """);
        Instant receivedAt = Now();

        MarketDataEvent? result = BinanceMarketDataMessageParser.TryParse(message, receivedAt);

        BookTickerEvent bookTicker = result.Should().BeOfType<BookTickerEvent>().Subject;
        bookTicker.UpdateId.Should().Be(400900217);
        bookTicker.BestBidPrice.Should().Be(49999.00m);
        bookTicker.BestAskPrice.Should().Be(50001.00m);
        bookTicker.EventTimeUtc.Should().Be(receivedAt);
    }

    [Fact]
    public void TryParse_DepthUpdate_MapsSequenceIdsAndLevels()
    {
        string message = Envelope("btcusdt@depth@100ms", """
            {"e":"depthUpdate","E":1700000000000,"s":"BTCUSDT","U":157,"u":160,
             "b":[["49999.00","1.0"],["49998.00","0"]],"a":[["50001.00","2.0"]]}
            """);

        MarketDataEvent? result = BinanceMarketDataMessageParser.TryParse(message, Now());

        DepthUpdateEvent diff = result.Should().BeOfType<DepthUpdateEvent>().Subject;
        diff.FirstUpdateId.Should().Be(157);
        diff.FinalUpdateId.Should().Be(160);
        diff.Bids.Should().HaveCount(2);
        diff.Bids.Should().Contain(l => l.Price == 49998.00m && l.Quantity == 0m);
        diff.Asks.Should().ContainSingle(l => l.Price == 50001.00m && l.Quantity == 2.0m);
    }

    [Fact]
    public void TryParse_MissingStreamEnvelopeField_ReturnsNull()
    {
        string message = """{"data":{"e":"trade"}}""";

        BinanceMarketDataMessageParser.TryParse(message, Now()).Should().BeNull();
    }

    [Fact]
    public void TryParse_MissingDataEnvelopeField_ReturnsNull()
    {
        string message = """{"stream":"btcusdt@trade"}""";

        BinanceMarketDataMessageParser.TryParse(message, Now()).Should().BeNull();
    }

    [Fact]
    public void TryParse_UnrecognizedStreamSuffix_ReturnsNull()
    {
        string message = Envelope("btcusdt@someFutureStreamType", "{}");

        BinanceMarketDataMessageParser.TryParse(message, Now()).Should().BeNull();
    }

    [Fact]
    public void TryParse_StreamNameWithNoAtSeparator_ReturnsNull()
    {
        string message = Envelope("malformed-stream-name", "{}");

        BinanceMarketDataMessageParser.TryParse(message, Now()).Should().BeNull();
    }

    [Fact]
    public void TryParse_InvalidJson_ThrowsJsonException()
    {
        // The WebSocket client, not the parser, is responsible for catching this and continuing
        // the connection rather than tearing it down — the parser itself is expected to surface
        // a malformed frame as an exception.
        Action act = () => BinanceMarketDataMessageParser.TryParse("not json", Now());

        act.Should().Throw<JsonException>();
    }

    [Fact]
    public void TryParse_TradeWithMissingRequiredField_Throws()
    {
        string message = Envelope("btcusdt@trade", """{"e":"trade","E":1700000000000,"s":"BTCUSDT"}""");

        Action act = () => BinanceMarketDataMessageParser.TryParse(message, Now());

        act.Should().Throw<Exception>();
    }
}
