using TradingBot.Application.Charting;
using TradingBot.Application.Tests.Dashboard;
using TradingBot.Domain.Candles;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.Charting;

/// <summary>Coverage for <see cref="ChartDataService"/>. Reuses <see cref="FakeKlineHistoryClient"/>
/// from the Dashboard tests rather than duplicating an identical fake.</summary>
public sealed class ChartDataServiceTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    private static Instant At(int minute) => Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(minute));

    private static Candle Bar(int minute, decimal close, decimal volume = 10m) =>
        Candle.Create(BtcUsdt, KlineInterval.OneMinute, At(minute), At(minute + 1), close, close, close, close, volume, close * volume, 1, true);

    // ---- Normal ----

    [Fact]
    public async Task GetChartAsync_CandlesAvailable_MapsEveryField()
    {
        var klineClient = new FakeKlineHistoryClient();
        klineClient.CandlesBySymbol[BtcUsdt.Value] = [Bar(0, 100m), Bar(1, 110m)];
        var sut = new ChartDataService(klineClient);

        ChartSnapshot result = await sut.GetChartAsync(BtcUsdt, 20, CancellationToken.None);

        result.CandlesAvailable.Should().BeTrue();
        result.Candles.Should().HaveCount(2);
        result.Candles[1].Close.Should().Be(110m);
        result.Candles[1].OpenTimeUtc.Should().Be(At(1));
    }

    // ---- Boundary: non-positive candle count defers to the service's own default ----

    [Fact]
    public async Task GetChartAsync_NonPositiveCandleCount_StillFetchesSuccessfully()
    {
        var klineClient = new FakeKlineHistoryClient();
        klineClient.CandlesBySymbol[BtcUsdt.Value] = [Bar(0, 100m)];
        var sut = new ChartDataService(klineClient);

        ChartSnapshot result = await sut.GetChartAsync(BtcUsdt, 0, CancellationToken.None);

        result.CandlesAvailable.Should().BeTrue();
        result.Candles.Should().ContainSingle();
    }

    // ---- Failure ----

    [Fact]
    public async Task GetChartAsync_FetchFails_ReportsUnavailableWithReason()
    {
        var klineClient = new FakeKlineHistoryClient();
        klineClient.FailingSymbols.Add(BtcUsdt.Value);
        var sut = new ChartDataService(klineClient);

        ChartSnapshot result = await sut.GetChartAsync(BtcUsdt, 20, CancellationToken.None);

        result.CandlesAvailable.Should().BeFalse();
        result.CandlesUnavailableReason.Should().NotBeNullOrWhiteSpace();
        result.Candles.Should().BeEmpty();
    }

    // ---- Concurrency ----

    [Fact]
    public async Task GetChartAsync_ManyParallelCalls_AllSucceedConsistently()
    {
        var klineClient = new FakeKlineHistoryClient();
        klineClient.CandlesBySymbol[BtcUsdt.Value] = [Bar(0, 100m)];
        var sut = new ChartDataService(klineClient);

        var tasks = Enumerable.Range(0, 20).Select(_ => sut.GetChartAsync(BtcUsdt, 20, CancellationToken.None));
        ChartSnapshot[] results = await Task.WhenAll(tasks);

        results.Should().OnlyContain(r => r.CandlesAvailable && r.Candles.Count == 1);
    }
}
