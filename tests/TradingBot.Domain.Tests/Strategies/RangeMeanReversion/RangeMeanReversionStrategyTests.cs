using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using TradingBot.Domain.Signals;
using TradingBot.Domain.Strategies;
using TradingBot.Domain.Strategies.RangeMeanReversion;
using TradingBot.Domain.Tests.Indicators;
using TradingBot.Domain.Trading;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Strategies.RangeMeanReversion;

public sealed class RangeMeanReversionStrategyTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Instant Now = CandleFixture.At(200);

    private static readonly Dictionary<string, string> SmallPeriodParameters = new()
    {
        ["RsiPeriod"] = "5",
        ["AtrPeriod"] = "5",
        ["SwingLookback"] = "1",
        ["SupportResistanceTolerancePercent"] = "1",
        ["StructureBreakSafeguardLookbackBars"] = "10",
    };

    // Oscillates between support ~100 (two confirmed swing lows) and resistance ~110 (two
    // confirmed swing highs), settling into a decline toward support on the final bars - RSI
    // computed by hand from these exact closes comes out to ~38.7, and ATR(5) to ~3.018.
    private static List<Candle> OversoldNearSupportCandles() => CandleFixture.FromCloses(
        [105m, 100m, 106m, 110m, 106m, 100m, 106m, 110m, 106m, 104m, 102m, 101m]);

    // The mirror image: oscillates between the same two boundaries, settling into a rally toward
    // resistance - RSI comes out to ~61.3 by the same hand computation (gains/losses swapped).
    private static List<Candle> OverboughtNearResistanceCandles() => CandleFixture.FromCloses(
        [105m, 110m, 104m, 100m, 104m, 110m, 104m, 100m, 104m, 106m, 108m, 109m]);

    private static MarketRegimeClassification RangingRegime(decimal confidence = 0.8m) =>
        new(MarketRegime.Ranging, null, Percentage.Create(confidence), Now, "Ranging per test fixture.");

    private static StrategyContext Context(List<Candle> candles, MarketRegimeClassification? regime, Dictionary<string, string>? parameters = null) =>
        new(BtcUsdt, candles, [], null, regime, parameters ?? SmallPeriodParameters, Now);

    [Fact]
    public void Evaluate_OversoldNearSupport_ProposesABuyIntent()
    {
        var strategy = new RangeMeanReversionStrategy();
        Dictionary<string, string> parameters = new(SmallPeriodParameters) { ["OversoldRsiThreshold"] = "40" };
        StrategyContext context = Context(OversoldNearSupportCandles(), RangingRegime(), parameters);

        IReadOnlyList<TradeIntent> intents = strategy.Evaluate(context);

        intents.Should().ContainSingle();
        intents[0].Side.Should().Be(TradeSide.Buy);
        intents[0].Rationale.Should().Contain("oversold near support");
    }

    [Fact]
    public void Evaluate_OverboughtNearResistance_ProposesASellIntent()
    {
        var strategy = new RangeMeanReversionStrategy();
        Dictionary<string, string> parameters = new(SmallPeriodParameters) { ["OverboughtRsiThreshold"] = "60" };
        StrategyContext context = Context(OverboughtNearResistanceCandles(), RangingRegime(), parameters);

        IReadOnlyList<TradeIntent> intents = strategy.Evaluate(context);

        intents.Should().ContainSingle();
        intents[0].Side.Should().Be(TradeSide.Sell);
        intents[0].Rationale.Should().Contain("overbought near resistance");
    }

    [Fact]
    public void Evaluate_OscillatorNotExtremeEnoughUnderDefaultThreshold_ReturnsEmpty()
    {
        // Same fixture as the happy path, but the default OversoldRsiThreshold (30) is stricter
        // than the ~38.7 RSI this series actually produces.
        var strategy = new RangeMeanReversionStrategy();
        StrategyContext context = Context(OversoldNearSupportCandles(), RangingRegime(), SmallPeriodParameters);

        strategy.Evaluate(context).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_RegimeNotRanging_ReturnsEmpty()
    {
        var strategy = new RangeMeanReversionStrategy();
        MarketRegimeClassification trending = new(MarketRegime.Trending, SignalDirection.Bullish, Percentage.Create(0.8m), Now, "Trending.");
        Dictionary<string, string> parameters = new(SmallPeriodParameters) { ["OversoldRsiThreshold"] = "40" };

        strategy.Evaluate(Context(OversoldNearSupportCandles(), trending, parameters)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_MissingRegime_ReturnsEmpty()
    {
        var strategy = new RangeMeanReversionStrategy();

        strategy.Evaluate(Context(OversoldNearSupportCandles(), null)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_RegimeConfidenceBelowMinimum_ReturnsEmpty()
    {
        var strategy = new RangeMeanReversionStrategy();
        Dictionary<string, string> parameters = new(SmallPeriodParameters) { ["OversoldRsiThreshold"] = "40" };

        strategy.Evaluate(Context(OversoldNearSupportCandles(), RangingRegime(confidence: 0.1m), parameters)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_RecentStructureBreak_TriggersTheTrendingMarketSafeguard()
    {
        var strategy = new RangeMeanReversionStrategy();
        List<Candle> withBreakout = [.. OversoldNearSupportCandles(), CandleFixture.MakeCandle(12, 115m, 115m, 115m, 115m)];
        Dictionary<string, string> parameters = new(SmallPeriodParameters) { ["OversoldRsiThreshold"] = "40" };

        strategy.Evaluate(Context(withBreakout, RangingRegime(), parameters)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_NoSupportResistanceLevelsDetected_ReturnsEmpty()
    {
        var strategy = new RangeMeanReversionStrategy();
        List<Candle> flat = CandleFixture.FromCloses(Enumerable.Repeat(100m, 12).ToList());

        strategy.Evaluate(Context(flat, RangingRegime(), SmallPeriodParameters)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_RangeTooNarrowRelativeToAtr_ReturnsEmpty()
    {
        var strategy = new RangeMeanReversionStrategy();
        Dictionary<string, string> parameters = new(SmallPeriodParameters)
        {
            ["OversoldRsiThreshold"] = "40",
            ["MinimumRangeWidthAtrMultiple"] = "100",
        };

        strategy.Evaluate(Context(OversoldNearSupportCandles(), RangingRegime(), parameters)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_RewardToRiskBelowMinimum_ReturnsEmpty()
    {
        var strategy = new RangeMeanReversionStrategy();
        Dictionary<string, string> parameters = new(SmallPeriodParameters)
        {
            ["OversoldRsiThreshold"] = "40",
            ["MinimumRewardToRiskRatio"] = "100",
        };

        strategy.Evaluate(Context(OversoldNearSupportCandles(), RangingRegime(), parameters)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_WithNullContext_Throws()
    {
        var strategy = new RangeMeanReversionStrategy();

        Action act = () => strategy.Evaluate(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Evaluate_EmptyCandles_ReturnsEmpty()
    {
        var strategy = new RangeMeanReversionStrategy();

        strategy.Evaluate(Context([], RangingRegime())).Should().BeEmpty();
    }
}
