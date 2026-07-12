using TradingBot.Domain.Backtesting;
using TradingBot.Domain.Candles;
using TradingBot.Domain.CircuitBreakers;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.PaperTrading;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Sizing;
using TradingBot.Domain.Strategies;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;
using FakeStrategy = TradingBot.Domain.Tests.Backtesting.FakeStrategy;

namespace TradingBot.Domain.Tests.PaperTrading;

/// <summary>
/// Coverage for <see cref="PaperTradingEngine"/>. Every scenario mirrors an equivalent
/// <c>BacktestEngineTests</c> scenario bar-for-bar, feeding candles one at a time via
/// <see cref="PaperTradingEngine.ProcessBar"/> instead of a pre-loaded array, with hand-verified
/// expected values.
/// </summary>
public sealed class PaperTradingEngineTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Asset Usdt = Asset.Create("USDT");

    private static Instant At(int minute) => Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(minute));

    private static Candle Bar(int minute, decimal open, decimal high, decimal low, decimal close, decimal volume = 1000m) =>
        Candle.Create(BtcUsdt, KlineInterval.OneMinute, At(minute), At(minute + 1), open, high, low, close, volume, close * volume, tradeCount: 1, isClosed: true);

    private static TradingPolicy ValidPolicy() => TradingPolicy.Create(
        SafetyCeilings.Default, OperatingMode.Paper, liveTradingEnabled: false, futuresEnabled: false,
        Percentage.FromPercent(2m), Percentage.FromPercent(5m), maxOpenPositions: 10, maxOrderNotional: 50_000m,
        allowedSymbols: [BtcUsdt]);

    private static PaperTradingEngine BuildEngine(
        Func<StrategyContext, IReadOnlyList<TradeIntent>> strategyEvaluate,
        SimulatedExecutionConfig? executionConfig = null,
        CircuitBreakerParameters? circuitBreakerParameters = null,
        decimal initialEquity = 100_000m) =>
        PaperTradingEngine.Create(
            BtcUsdt, Usdt, new FakeStrategy(strategyEvaluate), new Dictionary<string, string>(), initialEquity, ValidPolicy(), SafetyCeilings.Default,
            PositionSizingParameters.Create(PositionSizingMethod.Fixed, fixedQuantity: 1m),
            circuitBreakerParameters ?? CircuitBreakerParameters.Create(),
            executionConfig ?? SimulatedExecutionConfig.Create(0m, 0m, 0m, latencyBars: 1, Percentage.FromPercent(100m)), At(0));

    private static TradeIntent BuyIntent(StrategyContext context, decimal entry, decimal? stop = null, decimal? target = null) =>
        TradeIntent.Create(
            "FakeStrategy", context.Symbol, TradeSide.Buy, Quantity.Create(1m), "Test.", context.EvaluatedAtUtc,
            Price.Create(entry), stop is { } s ? Price.Create(s) : null, target is { } t ? Price.Create(t) : null);

    // ---- Normal: open -> take-profit -> close, one bar at a time ----

    [Fact]
    public void ProcessBar_TakeProfitHit_ClosesPositionAndRecordsTrade()
    {
        PaperTradingEngine engine = BuildEngine(ctx => ctx.Candles.Count == 1 ? [BuyIntent(ctx, 100m, stop: 90m, target: 120m)] : []);

        engine.ProcessBar(Bar(0, 100m, 100m, 100m, 100m)); // propose
        engine.ProcessBar(Bar(1, 100m, 100m, 100m, 100m)); // fill @ open 100
        engine.ProcessBar(Bar(2, 100m, 100m, 100m, 110m)); // no exit yet
        SimulatedLedgerSnapshot snapshot = engine.ProcessBar(Bar(3, 110m, 110m, 110m, 120m)); // close >= target -> exit @ 120

        snapshot.Trades.Should().ContainSingle();
        BacktestTrade trade = snapshot.Trades[0];
        trade.Reason.Should().Be(ExitReason.TakeProfit);
        trade.ExitPrice.Value.Should().Be(120m);
        trade.RealizedPnlDelta.Should().Be(20m);
        snapshot.CashEquity.Should().Be(100_000m + 20m);
    }

    [Fact]
    public void ProcessBar_StopLossHit_ClosesPositionWithLoss()
    {
        PaperTradingEngine engine = BuildEngine(ctx => ctx.Candles.Count == 1 ? [BuyIntent(ctx, 100m, stop: 90m, target: 120m)] : []);

        engine.ProcessBar(Bar(0, 100m, 100m, 100m, 100m));
        engine.ProcessBar(Bar(1, 100m, 100m, 100m, 100m));
        engine.ProcessBar(Bar(2, 100m, 100m, 100m, 95m));
        SimulatedLedgerSnapshot snapshot = engine.ProcessBar(Bar(3, 95m, 95m, 95m, 89m));

        BacktestTrade trade = snapshot.Trades.Should().ContainSingle().Which;
        trade.Reason.Should().Be(ExitReason.StopLoss);
        trade.RealizedPnlDelta.Should().Be(-11m);
    }

    // ---- Fees ----

    [Fact]
    public void ProcessBar_WithFees_DeductsFeeOnEveryFill()
    {
        SimulatedExecutionConfig execConfig = SimulatedExecutionConfig.Create(100m, 0m, 0m, latencyBars: 1, Percentage.FromPercent(100m));
        PaperTradingEngine engine = BuildEngine(
            ctx => ctx.Candles.Count == 1 ? [BuyIntent(ctx, 100m, stop: 90m, target: 110m)] : [], executionConfig: execConfig);

        engine.ProcessBar(Bar(0, 100m, 100m, 100m, 100m));
        engine.ProcessBar(Bar(1, 100m, 100m, 100m, 100m));
        SimulatedLedgerSnapshot snapshot = engine.ProcessBar(Bar(2, 100m, 100m, 100m, 110m));

        // Entry fee: 100 * 1 * 1% = 1. Exit fee: 110 * 1 * 1% = 1.1. Gain: 10.
        snapshot.TotalFees.Should().Be(2.1m);
        snapshot.CashEquity.Should().Be(100_000m + 10m - 2.1m);
    }

    // ---- Boundary: unrealized PnL while a position is still open ----

    [Fact]
    public void ProcessBar_PositionStillOpen_LedgerReflectsUnrealizedPnl()
    {
        PaperTradingEngine engine = BuildEngine(ctx => ctx.Candles.Count == 1 ? [BuyIntent(ctx, 100m)] : []);

        engine.ProcessBar(Bar(0, 100m, 100m, 100m, 100m));
        engine.ProcessBar(Bar(1, 100m, 100m, 100m, 100m));
        SimulatedLedgerSnapshot snapshot = engine.ProcessBar(Bar(2, 100m, 100m, 100m, 115m));

        snapshot.Trades.Should().BeEmpty("no stop/target configured, position stays open");
        snapshot.UnrealizedPnl.Should().Be(15m);
        snapshot.TotalEquity.Should().Be(100_000m + 15m);
    }

    // ---- No look-ahead: the strategy only ever sees bars observed so far ----

    [Fact]
    public void ProcessBar_StrategyNeverSeesFutureCandles()
    {
        List<IReadOnlyList<Candle>> observed = [];
        PaperTradingEngine engine = BuildEngine(ctx =>
        {
            observed.Add(ctx.Candles);
            return [];
        });

        for (int i = 0; i < 5; i++)
        {
            engine.ProcessBar(Bar(i, 100m + i, 100m + i, 100m + i, 100m + i));
        }

        observed.Should().HaveCount(5);
        for (int i = 0; i < observed.Count; i++)
        {
            observed[i].Should().HaveCount(i + 1);
        }
    }

    // ---- Circuit breaker integration ----

    [Fact]
    public void ProcessBar_ConsecutiveLossTriggersCircuitBreaker_StopsFurtherEntries()
    {
        CircuitBreakerParameters cbParams = CircuitBreakerParameters.Create(maxConsecutiveLosses: 1);
        PaperTradingEngine engine = BuildEngine(
            ctx => ctx.Candles.Count is 1 or 4 ? [BuyIntent(ctx, 100m, stop: 99m)] : [], circuitBreakerParameters: cbParams);

        engine.ProcessBar(Bar(0, 100m, 100m, 100m, 100m)); // propose #1
        engine.ProcessBar(Bar(1, 100m, 100m, 100m, 100m)); // fill @ 100
        engine.ProcessBar(Bar(2, 100m, 100m, 100m, 98m)); // stop hit -> loss #1, breaker degrades safety
        engine.ProcessBar(Bar(3, 100m, 100m, 100m, 100m)); // strategy would propose #2, must be blocked
        SimulatedLedgerSnapshot snapshot = engine.ProcessBar(Bar(4, 100m, 100m, 100m, 98m));

        snapshot.Trades.Should().ContainSingle("the circuit breaker must prevent the second proposed entry");
    }

    // ---- Failure ----

    [Fact]
    public void Create_NonPositiveInitialEquity_Throws()
    {
        Action act = () => BuildEngine(_ => [], initialEquity: 0m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ProcessBar_NullCandle_Throws()
    {
        PaperTradingEngine engine = BuildEngine(_ => []);

        Action act = () => engine.ProcessBar(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- Concurrency: the engine's own lock serializes ProcessBar against concurrent Ledger reads ----

    [Fact]
    public void ProcessBar_ConcurrentLedgerReadsWhileProcessing_NeverThrowsOrCorrupts()
    {
        PaperTradingEngine engine = BuildEngine(ctx => ctx.Candles.Count == 1 ? [BuyIntent(ctx, 100m, stop: 90m, target: 120m)] : []);
        List<Candle> candles = [.. Enumerable.Range(0, 50).Select(i => Bar(i, 100m, 100m, 100m, 100m + (i % 3)))];

        Parallel.Invoke(
            () =>
            {
                foreach (Candle bar in candles)
                {
                    engine.ProcessBar(bar);
                }
            },
            () =>
            {
                for (int i = 0; i < 50; i++)
                {
                    _ = engine.Ledger;
                }
            });

        engine.Ledger.Should().NotBeNull();
    }

    // ---- Recovery: processing the same bar sequence twice via two independent engines is equivalent ----

    [Fact]
    public void ProcessBar_TwoIndependentEnginesSameBarSequence_ProduceEquivalentResults()
    {
        List<Candle> candles =
        [
            Bar(0, 100m, 100m, 100m, 100m),
            Bar(1, 100m, 100m, 100m, 100m),
            Bar(2, 100m, 100m, 100m, 110m),
            Bar(3, 110m, 110m, 110m, 120m),
        ];
        Func<StrategyContext, IReadOnlyList<TradeIntent>> strategy = ctx => ctx.Candles.Count == 1 ? [BuyIntent(ctx, 100m, stop: 90m, target: 120m)] : [];

        PaperTradingEngine first = BuildEngine(strategy);
        PaperTradingEngine second = BuildEngine(strategy);

        SimulatedLedgerSnapshot? lastFirst = null;
        SimulatedLedgerSnapshot? lastSecond = null;
        foreach (Candle bar in candles)
        {
            lastFirst = first.ProcessBar(bar);
            lastSecond = second.ProcessBar(bar);
        }

        lastFirst.Should().BeEquivalentTo(lastSecond);
    }
}
