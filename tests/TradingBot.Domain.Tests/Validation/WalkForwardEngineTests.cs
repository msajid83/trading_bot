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
using TradingBot.Domain.Validation;
using FakeStrategy = TradingBot.Domain.Tests.Backtesting.FakeStrategy;

namespace TradingBot.Domain.Tests.Validation;

/// <summary>
/// Coverage for <see cref="WalkForwardEngine"/>. Every fold's candles and expected PnL are
/// hand-verified, following this codebase's established testing philosophy.
/// </summary>
public sealed class WalkForwardEngineTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Asset Usdt = Asset.Create("USDT");

    private static Instant At(int minute) => Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(minute));

    private static Candle Bar(int minute, decimal open, decimal high, decimal low, decimal close) =>
        Candle.Create(BtcUsdt, KlineInterval.OneMinute, At(minute), At(minute + 1), open, high, low, close, 1000m, close * 1000m, tradeCount: 1, isClosed: true);

    private static TradingPolicy ValidPolicy() => TradingPolicy.Create(
        SafetyCeilings.Default, OperatingMode.WalkForward, liveTradingEnabled: false, futuresEnabled: false,
        Percentage.FromPercent(2m), Percentage.FromPercent(5m), maxOpenPositions: 10, maxOrderNotional: 50_000m,
        allowedSymbols: [BtcUsdt]);

    private static BacktestConfig BuildTemplate(IReadOnlyList<Candle> candles, decimal initialEquity = 1000m) =>
        BacktestConfig.Create(
            BtcUsdt, Usdt, candles,
            new FakeStrategy(ctx => ctx.Candles.Count == 1
                ? [TradeIntent.Create("Fake", ctx.Symbol, TradeSide.Buy, Quantity.Create(1m), "Test.", ctx.EvaluatedAtUtc, Price.Create(ctx.Candles[0].Close))]
                : []),
            new Dictionary<string, string>(), initialEquity, ValidPolicy(), SafetyCeilings.Default,
            PositionSizingParameters.Create(PositionSizingMethod.Fixed, fixedQuantity: 1m),
            CircuitBreakerParameters.Create(),
            SimulatedExecutionConfig.Create(0m, 0m, 0m, latencyBars: 1, Percentage.FromPercent(100m)));

    // ---- Normal: one profitable fold, one losing fold ----

    [Fact]
    public void Run_TwoFolds_PartitionsCandlesAndScoresEachFoldIndependently()
    {
        List<Candle> candles =
        [
            Bar(0, 100m, 100m, 100m, 100m), // fold 0: propose entry @ close 100
            Bar(1, 100m, 100m, 100m, 110m), // fold 0: fill @ open 100, forced close @ close 110 -> +10
            Bar(2, 50m, 50m, 50m, 50m), // fold 1: propose entry @ close 50
            Bar(3, 50m, 50m, 50m, 40m), // fold 1: fill @ open 50, forced close @ close 40 -> -10
        ];

        WalkForwardResult result = WalkForwardEngine.Run(BuildTemplate(candles), foldCount: 2);

        result.TotalFolds.Should().Be(2);
        result.Folds[0].StartTimeUtc.Should().Be(At(0));
        result.Folds[0].EndTimeUtc.Should().Be(At(2));
        result.Folds[1].StartTimeUtc.Should().Be(At(2));
        result.Folds[1].EndTimeUtc.Should().Be(At(4));

        result.Folds[0].Result.FinalEquity.Should().Be(1010m);
        result.Folds[1].Result.FinalEquity.Should().Be(990m);
        result.ProfitableFolds.Should().Be(1);
        result.StabilityScore.Value.Should().Be(0.5m);
        result.TotalTrades.Should().Be(2);
        result.TotalWinningTrades.Should().Be(1);
        result.AggregateWinRate.Value.Should().Be(0.5m);
        result.WorstDrawdown.Value.Should().BeGreaterThan(0m, "fold 1 lost money and must contribute a nonzero drawdown");
    }

    // ---- Boundary: a single fold covers the entire series ----

    [Fact]
    public void Run_SingleFold_CoversEntireSeries()
    {
        List<Candle> candles = [Bar(0, 100m, 100m, 100m, 100m), Bar(1, 100m, 100m, 100m, 110m)];

        WalkForwardResult result = WalkForwardEngine.Run(BuildTemplate(candles), foldCount: 1);

        result.TotalFolds.Should().Be(1);
        result.Folds[0].Result.FinalEquity.Should().Be(BacktestEngine.Run(BuildTemplate(candles)).FinalEquity);
    }

    // ---- Boundary: an uneven split absorbs the remainder into the final fold ----

    [Fact]
    public void Run_UnevenSplit_FinalFoldAbsorbsRemainder()
    {
        List<Candle> candles = [.. Enumerable.Range(0, 5).Select(i => Bar(i, 100m, 100m, 100m, 100m))];

        WalkForwardResult result = WalkForwardEngine.Run(BuildTemplate(candles), foldCount: 2);

        result.Folds[0].Result.EquityCurve.Should().HaveCount(2, "5 candles / 2 folds = 2 per fold, remainder goes to the last fold");
        result.Folds[1].Result.EquityCurve.Should().HaveCount(3);
    }

    // ---- Failure ----

    [Fact]
    public void Run_ZeroFoldCount_Throws()
    {
        Action act = () => WalkForwardEngine.Run(BuildTemplate([Bar(0, 100m, 100m, 100m, 100m)]), foldCount: 0);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Run_FoldCountExceedsCandleCount_Throws()
    {
        Action act = () => WalkForwardEngine.Run(BuildTemplate([Bar(0, 100m, 100m, 100m, 100m)]), foldCount: 2);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Run_NullTemplate_Throws()
    {
        Action act = () => WalkForwardEngine.Run(null!, foldCount: 1);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- Concurrency / reproducibility ----

    [Fact]
    public void Run_ManyParallelRunsOfSameTemplate_AllProduceEquivalentResults()
    {
        List<Candle> candles =
        [
            Bar(0, 100m, 100m, 100m, 100m),
            Bar(1, 100m, 100m, 100m, 110m),
            Bar(2, 50m, 50m, 50m, 50m),
            Bar(3, 50m, 50m, 50m, 40m),
        ];
        BacktestConfig template = BuildTemplate(candles);

        var results = new WalkForwardResult[20];
        Parallel.For(0, 20, i => results[i] = WalkForwardEngine.Run(template, foldCount: 2));

        results.Should().AllSatisfy(r => r.Should().BeEquivalentTo(results[0]));
    }

    // ---- Recovery: reusing the same template for two different fold counts is independent ----

    [Fact]
    public void Run_SameTemplateDifferentFoldCounts_ProducesIndependentResults()
    {
        List<Candle> candles = [.. Enumerable.Range(0, 4).Select(i => Bar(i, 100m, 100m, 100m, 100m))];
        BacktestConfig template = BuildTemplate(candles);

        WalkForwardResult twoFolds = WalkForwardEngine.Run(template, foldCount: 2);
        WalkForwardResult fourFolds = WalkForwardEngine.Run(template, foldCount: 4);

        twoFolds.TotalFolds.Should().Be(2);
        fourFolds.TotalFolds.Should().Be(4);
        template.Candles.Should().HaveCount(4, "the original template's candle list must not be mutated by either run");
    }
}
