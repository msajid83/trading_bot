using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Application.MarketData;
using TradingBot.Domain.Candles;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.MarketData;

public sealed class CandleEngineTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly KlineInterval OneMinute = KlineInterval.OneMinute;
    private static readonly KlineInterval FiveMinute = KlineInterval.Create("5m");

    private static Instant At(int seconds) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddSeconds(seconds));

    private static CandleEngineOptions Options(int maxConsecutiveFailures = 5) => new()
    {
        WarmUpCandleCount = 10,
        MaxRetainedCandlesPerSeries = 100,
        MaxConsecutiveFailuresBeforeQuarantine = maxConsecutiveFailures,
        BackpressureBufferCapacity = 1000,
    };

    private static AggregateTradeEvent AggTrade(long id, decimal price, int seconds) =>
        AggregateTradeEvent.Create(BtcUsdt, At(seconds), id, price, 1m, id, id, At(seconds), isBuyerMarketMaker: false);

    private static CandleEngine CreateSut(
        IReadOnlyList<MarketDataEvent> events, CandleEngineOptions? options = null, IKlineHistoryClient? historyClient = null) =>
        new(
            new FakeMarketDataStreamClient(events),
            historyClient ?? new FakeKlineHistoryClient([]),
            TimeProvider.System,
            NullLogger<CandleEngine>.Instance,
            options ?? Options());

    private static async Task<List<CandleUpdate>> CollectAsync(CandleEngine sut, IReadOnlyList<KlineInterval> intervals)
    {
        List<CandleUpdate> updates = [];
        await foreach (CandleUpdate update in sut.RunAsync(BtcUsdt, intervals, CancellationToken.None))
        {
            updates.Add(update);
        }
        return updates;
    }

    [Fact]
    public async Task RunAsync_WithNoIntervals_Throws()
    {
        CandleEngine sut = CreateSut([]);

        Func<Task> act = () => CollectAsync(sut, []);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task RunAsync_SingleTrade_YieldsOneOpenCandleUpdate()
    {
        CandleEngine sut = CreateSut([AggTrade(1, 100m, 5)]);

        List<CandleUpdate> updates = await CollectAsync(sut, [OneMinute]);

        updates.Should().ContainSingle();
        updates[0].IsNewlyClosed.Should().BeFalse();
        updates[0].Candle.Close.Should().Be(100m);
    }

    [Fact]
    public async Task RunAsync_MultipleIntervals_YieldsAnUpdatePerIntervalForEachTrade()
    {
        CandleEngine sut = CreateSut([AggTrade(1, 100m, 5)]);

        List<CandleUpdate> updates = await CollectAsync(sut, [OneMinute, FiveMinute]);

        updates.Should().HaveCount(2);
        updates.Select(u => u.Interval).Should().BeEquivalentTo([OneMinute, FiveMinute]);
    }

    [Fact]
    public async Task RunAsync_TradeInANewBucket_YieldsTheClosedCandleBeforeTheNewOne()
    {
        CandleEngine sut = CreateSut([AggTrade(1, 100m, 5), AggTrade(2, 200m, 65)]);

        List<CandleUpdate> updates = await CollectAsync(sut, [OneMinute]);

        updates.Should().HaveCount(3);
        updates[0].IsNewlyClosed.Should().BeFalse();
        updates[1].IsNewlyClosed.Should().BeTrue();
        updates[1].Candle.Close.Should().Be(100m);
        updates[2].IsNewlyClosed.Should().BeFalse();
        updates[2].Candle.Open.Should().Be(200m);
    }

    [Fact]
    public async Task RunAsync_EventForADifferentSymbol_IsIgnored()
    {
        AggregateTradeEvent otherSymbolTrade = AggregateTradeEvent.Create(
            Symbol.Create("ETHUSDT"), At(1), 1, 100m, 1m, 1, 1, At(1), isBuyerMarketMaker: false);
        CandleEngine sut = CreateSut([otherSymbolTrade]);

        List<CandleUpdate> updates = await CollectAsync(sut, [OneMinute]);

        updates.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_NonTradeEvent_IsIgnored()
    {
        BookTickerEvent bookTicker = BookTickerEvent.Create(BtcUsdt, At(1), 1, 99m, 1m, 101m, 1m);
        CandleEngine sut = CreateSut([bookTicker]);

        List<CandleUpdate> updates = await CollectAsync(sut, [OneMinute]);

        updates.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_OutOfOrderTradesReachingTheThreshold_QuarantinesAndStopsProcessing()
    {
        // First trade at t=65 opens a bucket; every subsequent earlier trade is out-of-order.
        CandleEngine sut = CreateSut(
            [AggTrade(1, 100m, 65), AggTrade(2, 100m, 1), AggTrade(3, 100m, 2), AggTrade(4, 100m, 3)],
            Options(maxConsecutiveFailures: 2));

        // Trade 1 succeeds (1 update). Trades 2 and 3 are out-of-order (2 consecutive failures ->
        // quarantined). Trade 4 arrives after quarantine and is silently dropped, producing no
        // further updates.
        List<CandleUpdate> updates = await CollectAsync(sut, [OneMinute]);

        updates.Should().ContainSingle();
    }

    [Fact]
    public async Task RunAsync_WarmUpFailure_IsNonFatalAndLiveTradesStillProduceUpdates()
    {
        CandleEngine sut = CreateSut([AggTrade(1, 100m, 5)], historyClient: new FakeKlineHistoryClient([], throwOnCall: true));

        List<CandleUpdate> updates = await CollectAsync(sut, [OneMinute]);

        updates.Should().ContainSingle();
    }

    [Fact]
    public async Task RunAsync_WarmUpSucceeds_FetchesHistoryForEveryConfiguredInterval()
    {
        Candle seed = Candle.Create(BtcUsdt, OneMinute, At(0), At(60), 1m, 1m, 1m, 1m, 1m, 1m, 1, isClosed: true);
        var historyClient = new FakeKlineHistoryClient([seed]);
        CandleEngine sut = CreateSut([], historyClient: historyClient);

        await CollectAsync(sut, [OneMinute, FiveMinute]);

        historyClient.CallCount.Should().Be(2);
    }
}
