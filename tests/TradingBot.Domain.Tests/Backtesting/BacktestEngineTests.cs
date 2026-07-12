using TradingBot.Domain.Backtesting;
using TradingBot.Domain.Candles;
using TradingBot.Domain.CircuitBreakers;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Sizing;
using TradingBot.Domain.Strategies;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Backtesting;

/// <summary>
/// Coverage for <see cref="BacktestEngine"/>. Every scenario uses hand-verified candle series and
/// expected values, following this codebase's established testing philosophy — the arithmetic is
/// computed once by hand, not re-derived by re-running the engine under test.
/// </summary>
public sealed class BacktestEngineTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Asset Usdt = Asset.Create("USDT");

    private static Instant At(int minute) => Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(minute));

    private static Candle Bar(int minute, decimal open, decimal high, decimal low, decimal close, decimal volume = 1000m) =>
        Candle.Create(BtcUsdt, KlineInterval.OneMinute, At(minute), At(minute + 1), open, high, low, close, volume, close * volume, tradeCount: 1, isClosed: true);

    private static TradingPolicy ValidPolicy() => TradingPolicy.Create(
        SafetyCeilings.Default, OperatingMode.Backtest, liveTradingEnabled: false, futuresEnabled: false,
        Percentage.FromPercent(2m), Percentage.FromPercent(5m), maxOpenPositions: 10, maxOrderNotional: 50_000m,
        allowedSymbols: [BtcUsdt]);

    private static BacktestConfig BuildConfig(
        IReadOnlyList<Candle> candles,
        Func<StrategyContext, IReadOnlyList<TradeIntent>> strategyEvaluate,
        SimulatedExecutionConfig? executionConfig = null,
        PositionSizingParameters? sizingParameters = null,
        CircuitBreakerParameters? circuitBreakerParameters = null,
        decimal initialEquity = 100_000m) =>
        BacktestConfig.Create(
            BtcUsdt, Usdt, candles, new FakeStrategy(strategyEvaluate), new Dictionary<string, string>(), initialEquity, ValidPolicy(),
            SafetyCeilings.Default, sizingParameters ?? PositionSizingParameters.Create(PositionSizingMethod.Fixed, fixedQuantity: 1m),
            circuitBreakerParameters ?? CircuitBreakerParameters.Create(),
            executionConfig ?? SimulatedExecutionConfig.Create(0m, 0m, 0m, latencyBars: 1, Percentage.FromPercent(100m)));

    private static TradeIntent BuyIntent(
        StrategyContext context, decimal entry, decimal? stop = null, decimal? target = null, decimal requestedQuantity = 1m) =>
        TradeIntent.Create(
            "FakeStrategy", context.Symbol, TradeSide.Buy, Quantity.Create(requestedQuantity), "Test.", context.EvaluatedAtUtc,
            Price.Create(entry), stop is { } s ? Price.Create(s) : null, target is { } t ? Price.Create(t) : null);

    // ---- Normal path: full open -> take-profit -> close lifecycle ----

    [Fact]
    public void Run_TakeProfitHit_ClosesPositionAndRecordsTrade()
    {
        List<Candle> candles =
        [
            Bar(0, 100m, 100m, 100m, 100m), // propose: entry 100, stop 90, target 120
            Bar(1, 100m, 100m, 100m, 100m), // fill bar (latency 1): filled at open 100
            Bar(2, 100m, 100m, 100m, 110m), // no exit yet
            Bar(3, 110m, 110m, 110m, 120m), // close >= target -> take-profit exit at 120
        ];

        BacktestConfig config = BuildConfig(
            candles, ctx => ctx.Candles.Count == 1 ? [BuyIntent(ctx, 100m, stop: 90m, target: 120m)] : []);

        BacktestResult result = BacktestEngine.Run(config);

        result.Trades.Should().ContainSingle();
        BacktestTrade trade = result.Trades[0];
        trade.Reason.Should().Be(ExitReason.TakeProfit);
        trade.ExitPrice.Value.Should().Be(120m);
        trade.ExitQuantity.Value.Should().Be(1m);
        trade.RealizedPnlDelta.Should().Be(20m);
        result.FinalEquity.Should().Be(config.InitialEquity + 20m);
    }

    [Fact]
    public void Run_StopLossHit_ClosesPositionWithLoss()
    {
        List<Candle> candles =
        [
            Bar(0, 100m, 100m, 100m, 100m),
            Bar(1, 100m, 100m, 100m, 100m),
            Bar(2, 100m, 100m, 100m, 95m),
            Bar(3, 95m, 95m, 95m, 89m), // close <= stop(90) -> stop-loss exit at 89
        ];

        BacktestConfig config = BuildConfig(
            candles, ctx => ctx.Candles.Count == 1 ? [BuyIntent(ctx, 100m, stop: 90m, target: 120m)] : []);

        BacktestResult result = BacktestEngine.Run(config);

        BacktestTrade trade = result.Trades.Should().ContainSingle().Which;
        trade.Reason.Should().Be(ExitReason.StopLoss);
        trade.RealizedPnlDelta.Should().Be(-11m);
    }

    // ---- Fees ----

    [Fact]
    public void Run_WithFees_DeductsFeeOnEveryFill()
    {
        List<Candle> candles =
        [
            Bar(0, 100m, 100m, 100m, 100m),
            Bar(1, 100m, 100m, 100m, 100m),
            Bar(2, 100m, 100m, 100m, 110m),
        ];

        SimulatedExecutionConfig execConfig = SimulatedExecutionConfig.Create(100m, 0m, 0m, latencyBars: 1, Percentage.FromPercent(100m));
        BacktestConfig config = BuildConfig(
            candles, ctx => ctx.Candles.Count == 1 ? [BuyIntent(ctx, 100m, stop: 90m, target: 110m)] : [], executionConfig: execConfig);

        BacktestResult result = BacktestEngine.Run(config);

        // Entry fee: 100 * 1 * 1% = 1. Exit fee: 110 * 1 * 1% = 1.1. Realized gain: 10.
        result.TotalFees.Should().Be(2.1m);
        result.FinalEquity.Should().Be(config.InitialEquity + 10m - 2.1m);
    }

    // ---- Latency ----

    [Fact]
    public void Run_Latency_DelaysFillUntilConfiguredBarsElapsed()
    {
        List<Candle> candles =
        [
            Bar(0, 100m, 100m, 100m, 100m), // propose
            Bar(1, 100m, 100m, 100m, 105m), // 1 bar elapsed; latency is 2, so must not fill yet
            Bar(2, 105m, 105m, 105m, 110m), // 2 bars elapsed; fills at open (105)
        ];

        SimulatedExecutionConfig execConfig = SimulatedExecutionConfig.Create(0m, 0m, 0m, latencyBars: 2, Percentage.FromPercent(100m));
        BacktestConfig config = BuildConfig(candles, ctx => ctx.Candles.Count == 1 ? [BuyIntent(ctx, 100m)] : [], executionConfig: execConfig);

        BacktestResult result = BacktestEngine.Run(config);

        result.EquityCurve[0].Equity.Should().Be(config.InitialEquity, "no fill has happened yet at the decision bar");
        result.EquityCurve[1].Equity.Should().Be(config.InitialEquity, "latency has not yet elapsed");
        result.EquityCurve[2].Equity.Should().Be(config.InitialEquity + 5m, "filled at open 105, unrealized gain to close 110 is 5");
    }

    // ---- Partial fills across bars ----

    [Fact]
    public void Run_LiquidityConstrained_FillsAccumulateAcrossMultipleBars()
    {
        List<Candle> candles =
        [
            Bar(0, 100m, 100m, 100m, 100m, volume: 1000m), // propose 10 units
            Bar(1, 100m, 100m, 100m, 100m, volume: 10m), // fillable = 10 * 30% = 3
            Bar(2, 100m, 100m, 100m, 100m, volume: 10m), // +3 = 6
            Bar(3, 100m, 100m, 100m, 100m, volume: 10m), // +3 = 9
            Bar(4, 100m, 100m, 100m, 100m, volume: 10m), // +1 = 10, fully filled
            Bar(5, 100m, 100m, 100m, 100m, volume: 10m), // no stop/target configured; position just sits open
        ];

        PositionSizingParameters sizing = PositionSizingParameters.Create(PositionSizingMethod.Fixed, fixedQuantity: 10m);
        SimulatedExecutionConfig execConfig = SimulatedExecutionConfig.Create(0m, 0m, 0m, latencyBars: 1, Percentage.FromPercent(30m));
        BacktestConfig config = BuildConfig(
            candles, ctx => ctx.Candles.Count == 1 ? [BuyIntent(ctx, 100m, requestedQuantity: 10m)] : [],
            executionConfig: execConfig, sizingParameters: sizing);

        BacktestResult result = BacktestEngine.Run(config);

        // No stop/target ever fires, so the only trade is the forced close at the end of the backtest,
        // and its exit quantity proves every partial fill accumulated to the full requested size.
        BacktestTrade trade = result.Trades.Should().ContainSingle().Which;
        trade.Reason.Should().Be(ExitReason.EndOfBacktest);
        trade.ExitQuantity.Value.Should().Be(10m);
    }

    // ---- No look-ahead ----

    [Fact]
    public void Run_StrategyNeverSeesFutureCandles()
    {
        List<Candle> candles = [.. Enumerable.Range(0, 10).Select(i => Bar(i, 100m + i, 100m + i, 100m + i, 100m + i))];
        List<IReadOnlyList<Candle>> observed = [];

        BacktestConfig config = BuildConfig(candles, ctx =>
        {
            observed.Add(ctx.Candles);
            return [];
        });

        BacktestEngine.Run(config);

        observed.Should().HaveCount(10);
        for (int i = 0; i < observed.Count; i++)
        {
            observed[i].Should().HaveCount(i + 1, $"at bar {i} only {i + 1} candles should ever be visible");
            observed[i][^1].Should().BeSameAs(candles[i]);
        }
    }

    // ---- Circuit breaker integration ----

    [Fact]
    public void Run_ConsecutiveLossTriggersCircuitBreaker_StopsFurtherEntries()
    {
        List<Candle> candles =
        [
            Bar(0, 100m, 100m, 100m, 100m), // propose #1
            Bar(1, 100m, 100m, 100m, 100m), // fill @ 100, stop 99
            Bar(2, 100m, 100m, 100m, 98m), // stop hit -> loss #1; circuit breaker degrades safety state
            Bar(3, 100m, 100m, 100m, 100m), // strategy would propose #2, but should be blocked
            Bar(4, 100m, 100m, 100m, 98m),
            Bar(5, 100m, 100m, 100m, 98m),
        ];

        CircuitBreakerParameters cbParams = CircuitBreakerParameters.Create(maxConsecutiveLosses: 1);
        BacktestConfig config = BuildConfig(
            candles, ctx => ctx.Candles.Count is 1 or 4 ? [BuyIntent(ctx, 100m, stop: 99m)] : [], circuitBreakerParameters: cbParams);

        BacktestResult result = BacktestEngine.Run(config);

        result.Trades.Should().ContainSingle("the circuit breaker must prevent the second proposed entry");
        result.Trades[0].Reason.Should().Be(ExitReason.StopLoss);
    }

    // ---- Forced close at end of backtest ----

    [Fact]
    public void Run_PositionStillOpenAtEnd_ForceClosedAtFinalCandleClose()
    {
        List<Candle> candles =
        [
            Bar(0, 100m, 100m, 100m, 100m),
            Bar(1, 100m, 100m, 100m, 100m),
            Bar(2, 100m, 100m, 100m, 115m),
        ];

        BacktestConfig config = BuildConfig(candles, ctx => ctx.Candles.Count == 1 ? [BuyIntent(ctx, 100m)] : []);

        BacktestResult result = BacktestEngine.Run(config);

        BacktestTrade trade = result.Trades.Should().ContainSingle().Which;
        trade.Reason.Should().Be(ExitReason.EndOfBacktest);
        trade.ExitPrice.Value.Should().Be(115m);
        trade.RealizedPnlDelta.Should().Be(15m);
    }

    // ---- Config validation (failure) ----

    [Fact]
    public void BacktestConfig_Create_EmptyCandles_Throws()
    {
        Action act = () => BuildConfig([], _ => []);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void BacktestConfig_Create_UnsortedCandles_Throws()
    {
        List<Candle> candles = [Bar(5, 100m, 100m, 100m, 100m), Bar(0, 100m, 100m, 100m, 100m)];

        Action act = () => BuildConfig(candles, _ => []);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void BacktestConfig_Create_NonPositiveInitialEquity_Throws()
    {
        Action act = () => BuildConfig([Bar(0, 100m, 100m, 100m, 100m)], _ => [], initialEquity: 0m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ---- Reproducibility ----

    [Fact]
    public void Run_SameConfigTwice_ProducesEquivalentResults()
    {
        List<Candle> candles =
        [
            Bar(0, 100m, 100m, 100m, 100m),
            Bar(1, 100m, 100m, 100m, 100m),
            Bar(2, 100m, 100m, 100m, 110m),
            Bar(3, 110m, 110m, 110m, 120m),
        ];
        BacktestConfig config = BuildConfig(candles, ctx => ctx.Candles.Count == 1 ? [BuyIntent(ctx, 100m, stop: 90m, target: 120m)] : []);

        BacktestResult first = BacktestEngine.Run(config);
        BacktestResult second = BacktestEngine.Run(config);

        first.Should().BeEquivalentTo(second);
    }

    // ---- Concurrency ----

    [Fact]
    public void Run_ManyParallelRunsOfSameConfig_AllProduceEquivalentResults()
    {
        List<Candle> candles =
        [
            Bar(0, 100m, 100m, 100m, 100m),
            Bar(1, 100m, 100m, 100m, 100m),
            Bar(2, 100m, 100m, 100m, 110m),
            Bar(3, 110m, 110m, 110m, 120m),
        ];
        BacktestConfig config = BuildConfig(candles, ctx => ctx.Candles.Count == 1 ? [BuyIntent(ctx, 100m, stop: 90m, target: 120m)] : []);

        var results = new BacktestResult[20];
        Parallel.For(0, 20, i => results[i] = BacktestEngine.Run(config));

        results.Should().AllSatisfy(r => r.Should().BeEquivalentTo(results[0]));
    }
}
