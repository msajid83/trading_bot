using TradingBot.Domain.Backtesting;
using TradingBot.Domain.Candles;
using System.Globalization;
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

/// <summary>Coverage for <see cref="SensitivityAnalyzer"/>. Uses a strategy whose requested
/// quantity comes directly from a numeric parameter, so perturbing that parameter has an exact,
/// hand-verifiable effect on the backtest's final equity.</summary>
public sealed class SensitivityAnalyzerTests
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

    private static BacktestConfig BuildConfig(IReadOnlyList<Candle> candles, string qty) =>
        BacktestConfig.Create(
            BtcUsdt, Usdt, candles,
            new FakeStrategy(ctx => ctx.Candles.Count == 1
                ? [TradeIntent.Create(
                    "Fake", ctx.Symbol, TradeSide.Buy, Quantity.Create(decimal.Parse(ctx.ParameterValues["qty"], CultureInfo.InvariantCulture)), "Test.",
                    ctx.EvaluatedAtUtc, Price.Create(ctx.Candles[0].Close))]
                : []),
            new Dictionary<string, string> { ["qty"] = qty }, 1000m, ValidPolicy(), SafetyCeilings.Default,
            PositionSizingParameters.Create(PositionSizingMethod.Fixed, fixedQuantity: 100m), CircuitBreakerParameters.Create(),
            SimulatedExecutionConfig.Create(0m, 0m, 0m, latencyBars: 1, Percentage.FromPercent(100m)));

    private static readonly List<Candle> Candles = [Bar(0, 100m), Bar(1, 100m), Bar(2, 110m)];

    // ---- Normal: doubling the requested quantity doubles the gain ----

    [Fact]
    public void Analyze_DoublingQuantity_DoublesFinalEquityGain()
    {
        BacktestConfig baseConfig = BuildConfig(Candles, "1");

        SensitivityResult result = SensitivityAnalyzer.Analyze(baseConfig, "qty", perturbationFraction: 1m);

        result.BaseFinalEquity.Should().Be(1010m, "qty=1: entry@100, forced close@110, gain=10");
        result.PerturbedFinalEquity.Should().Be(1020m, "qty=2: gain doubles to 20");
        result.PercentChange.Should().BeApproximately(10m / 1010m, 0.0000001m);
        result.PerturbationFraction.Should().Be(1m);
    }

    // ---- Boundary: zero perturbation leaves the result unchanged ----

    [Fact]
    public void Analyze_ZeroPerturbation_ResultUnchanged()
    {
        BacktestConfig baseConfig = BuildConfig(Candles, "1");

        SensitivityResult result = SensitivityAnalyzer.Analyze(baseConfig, "qty", perturbationFraction: 0m);

        result.PerturbedFinalEquity.Should().Be(result.BaseFinalEquity);
        result.PercentChange.Should().Be(0m);
    }

    // ---- Boundary: a negative perturbation halves the quantity ----

    [Fact]
    public void Analyze_NegativePerturbation_ReducesEquityGain()
    {
        BacktestConfig baseConfig = BuildConfig(Candles, "2");

        SensitivityResult result = SensitivityAnalyzer.Analyze(baseConfig, "qty", perturbationFraction: -0.5m);

        result.BaseFinalEquity.Should().Be(1020m, "qty=2: gain=20");
        result.PerturbedFinalEquity.Should().Be(1010m, "qty=1: gain=10");
    }

    // ---- Failure ----

    [Fact]
    public void Analyze_ParameterNotPresent_Throws()
    {
        BacktestConfig baseConfig = BuildConfig(Candles, "1");

        Action act = () => SensitivityAnalyzer.Analyze(baseConfig, "doesNotExist", 0.1m);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Analyze_ParameterNotNumeric_Throws()
    {
        BacktestConfig baseConfig = BuildConfig(Candles, "not-a-number");

        Action act = () => SensitivityAnalyzer.Analyze(baseConfig, "qty", 0.1m);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Analyze_NullConfig_Throws()
    {
        Action act = () => SensitivityAnalyzer.Analyze(null!, "qty", 0.1m);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- AnalyzeMany: batch of parameters ----

    [Fact]
    public void AnalyzeMany_MultipleParameters_ReturnsOneResultPerParameter()
    {
        BacktestConfig baseConfig = BuildConfig(Candles, "1");
        var withSecondParam = BacktestConfig.Create(
            baseConfig.Symbol, baseConfig.QuoteAsset, baseConfig.Candles, baseConfig.Strategy,
            new Dictionary<string, string> { ["qty"] = "1", ["unused"] = "5" }, baseConfig.InitialEquity, baseConfig.Policy,
            baseConfig.Ceilings, baseConfig.SizingParameters, baseConfig.CircuitBreakerParameters, baseConfig.ExecutionConfig);

        IReadOnlyList<SensitivityResult> results = SensitivityAnalyzer.AnalyzeMany(withSecondParam, ["qty", "unused"], 1m);

        results.Should().HaveCount(2);
        results[0].ParameterName.Should().Be("qty");
        results[1].ParameterName.Should().Be("unused");
    }

    // ---- Concurrency ----

    [Fact]
    public void Analyze_ManyParallelCalls_AllProduceEquivalentResults()
    {
        BacktestConfig baseConfig = BuildConfig(Candles, "1");
        var results = new SensitivityResult[20];

        Parallel.For(0, 20, i => results[i] = SensitivityAnalyzer.Analyze(baseConfig, "qty", 1m));

        results.Should().AllSatisfy(r => r.Should().BeEquivalentTo(results[0]));
    }
}
