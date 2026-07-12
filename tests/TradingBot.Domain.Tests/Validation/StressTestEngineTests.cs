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

/// <summary>Coverage for <see cref="StressTestEngine"/> and <see cref="StressScenario"/>.</summary>
public sealed class StressTestEngineTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Asset Usdt = Asset.Create("USDT");

    private static Instant At(int minute) => Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(minute));

    private static Candle Bar(int minute, decimal close) =>
        Candle.Create(BtcUsdt, KlineInterval.OneMinute, At(minute), At(minute + 1), close, close, close, close, 1000m, close * 1000m, tradeCount: 1, isClosed: true);

    private static TradingPolicy ValidPolicy() => TradingPolicy.Create(
        SafetyCeilings.Default, OperatingMode.WalkForward, liveTradingEnabled: false, futuresEnabled: false,
        Percentage.FromPercent(2m), Percentage.FromPercent(5m), maxOpenPositions: 10, maxOrderNotional: 50_000m,
        allowedSymbols: [BtcUsdt]);

    private static BacktestConfig BuildConfig(IReadOnlyList<Candle> candles) =>
        BacktestConfig.Create(
            BtcUsdt, Usdt, candles,
            new FakeStrategy(ctx => ctx.Candles.Count == 1
                ? [TradeIntent.Create("Fake", ctx.Symbol, TradeSide.Buy, Quantity.Create(1m), "Test.", ctx.EvaluatedAtUtc, Price.Create(ctx.Candles[0].Close))]
                : []),
            new Dictionary<string, string>(), 1000m, ValidPolicy(), SafetyCeilings.Default,
            PositionSizingParameters.Create(PositionSizingMethod.Fixed, fixedQuantity: 1m), CircuitBreakerParameters.Create(),
            SimulatedExecutionConfig.Create(0m, 0m, 0m, latencyBars: 1, Percentage.FromPercent(100m)));

    private static readonly List<Candle> Candles = [Bar(0, 100m), Bar(1, 100m), Bar(2, 110m)];

    // ---- Normal: an execution-only scenario (no price shock) degrades results via fees ----

    [Fact]
    public void Run_ExecutionOnlyScenario_AppliesWorsenedFeesWithoutShockingPrice()
    {
        BacktestConfig baseConfig = BuildConfig(Candles);
        SimulatedExecutionConfig stressedExecution = SimulatedExecutionConfig.Create(100m, 0m, 0m, latencyBars: 1, Percentage.FromPercent(100m));
        StressScenario scenario = StressScenario.Create("High fees", stressedExecution);

        IReadOnlyList<StressTestResult> results = StressTestEngine.Run(baseConfig, [scenario]);

        results.Should().ContainSingle();
        results[0].ScenarioName.Should().Be("High fees");
        // Entry fee: 100 * 1 * 1% = 1. Exit fee: 110 * 1 * 1% = 1.1. Gain before fees: 10.
        results[0].Result.TotalFees.Should().Be(2.1m);
        results[0].Result.FinalEquity.Should().Be(1000m + 10m - 2.1m);
    }

    // ---- Normal: a price shock scales every candle's OHLC ----

    [Fact]
    public void Run_PriceCrashScenario_ScalesEveryCandleDownward()
    {
        BacktestConfig baseConfig = BuildConfig(Candles);
        StressScenario scenario = StressScenario.Create("20% crash", baseConfig.ExecutionConfig, priceShockFraction: -0.2m);

        IReadOnlyList<StressTestResult> results = StressTestEngine.Run(baseConfig, [scenario]);

        // Shocked candles: 80, 80, 88. Entry @ 80, forced close @ 88, gain = 8.
        results[0].Result.FinalEquity.Should().Be(1008m);
    }

    // ---- Boundary: zero shock leaves the candle series reference untouched ----

    [Fact]
    public void Run_ZeroShock_ReusesOriginalCandlesUnchanged()
    {
        BacktestConfig baseConfig = BuildConfig(Candles);
        StressScenario scenario = StressScenario.Create("No shock", baseConfig.ExecutionConfig, priceShockFraction: 0m);

        IReadOnlyList<StressTestResult> results = StressTestEngine.Run(baseConfig, [scenario]);

        results[0].Result.Should().BeEquivalentTo(BacktestEngine.Run(baseConfig));
    }

    // ---- Failure ----

    [Fact]
    public void StressScenario_Create_ShockAtOrBelowNegativeOne_Throws()
    {
        Action act = () => StressScenario.Create("Total wipeout", SimulatedExecutionConfig.Create(0m, 0m, 0m, 1, Percentage.FromPercent(100m)), priceShockFraction: -1m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void StressScenario_Create_BlankName_Throws()
    {
        Action act = () => StressScenario.Create("   ", SimulatedExecutionConfig.Create(0m, 0m, 0m, 1, Percentage.FromPercent(100m)));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Run_NullScenarios_Throws()
    {
        Action act = () => StressTestEngine.Run(BuildConfig(Candles), null!);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- Concurrency ----

    [Fact]
    public void Run_ManyParallelRuns_AllProduceEquivalentResults()
    {
        BacktestConfig baseConfig = BuildConfig(Candles);
        List<StressScenario> scenarios = [StressScenario.Create("20% crash", baseConfig.ExecutionConfig, -0.2m)];
        var results = new IReadOnlyList<StressTestResult>[20];

        Parallel.For(0, 20, i => results[i] = StressTestEngine.Run(baseConfig, scenarios));

        results.Should().AllSatisfy(r => r.Should().BeEquivalentTo(results[0]));
    }
}
