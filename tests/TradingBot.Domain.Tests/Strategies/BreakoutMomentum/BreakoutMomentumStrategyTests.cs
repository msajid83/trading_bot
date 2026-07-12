using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using TradingBot.Domain.Signals;
using TradingBot.Domain.Strategies;
using TradingBot.Domain.Strategies.BreakoutMomentum;
using TradingBot.Domain.Tests.Indicators;
using TradingBot.Domain.Trading;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Strategies.BreakoutMomentum;

public sealed class BreakoutMomentumStrategyTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Instant Now = CandleFixture.At(300);

    private static readonly Dictionary<string, string> MomentumParameters = new()
    {
        ["AtrPeriod"] = "3",
        ["RsiPeriod"] = "3",
        ["CompressionPeriod"] = "3",
        ["CompressionLookbackBars"] = "2",
        ["VolumeLookbackBars"] = "3",
        ["MomentumLookbackBars"] = "3",
    };

    // Strictly increasing closes -> RSI is always exactly 100 (no losses at all, matching
    // Indicators.RelativeStrengthIndexTests precedent), and the only breakout the series contains
    // (crossing the prior-window Donchian high at the very last bar) can't have "genuinely
    // elapsed" confirmation with only one trailing bar, so the strategy correctly falls through to
    // the momentum trigger.
    private static List<Candle> MomentumCandles() => CandleFixture.FromClosesWithVolume(
        [(100m, 100m), (101m, 100m), (102m, 100m), (103m, 100m), (104m, 100m), (105m, 100m),
         (106m, 100m), (107m, 100m), (108m, 100m), (110m, 200m)]);

    // Extends the momentum series with two more bars so the breakout (crossing the prior-window
    // Donchian high of 110) has a full trailing bar to genuinely confirm, and price never retests.
    private static readonly Dictionary<string, string> BreakoutParameters = new(MomentumParameters)
    {
        ["BreakoutConfirmationBars"] = "1",
        ["MinimumBullishRsi"] = "50",
    };

    private static List<Candle> BreakoutCandles() => CandleFixture.FromClosesWithVolume(
        [(100m, 100m), (101m, 100m), (102m, 100m), (103m, 100m), (104m, 100m), (105m, 100m),
         (106m, 100m), (107m, 100m), (108m, 100m), (110m, 100m), (111m, 100m), (112m, 200m)]);

    // Same shape, but after the breakout at 111 price dips to 110.3 (a shallow touch back near
    // the broken level, within the default retest tolerance) before resuming to 112.
    private static readonly Dictionary<string, string> RetestParameters = new(MomentumParameters)
    {
        ["CompressionLookbackBars"] = "3",
        ["BreakoutConfirmationBars"] = "1",
        ["MinimumBullishRsi"] = "50",
    };

    private static List<Candle> RetestCandles() => CandleFixture.FromClosesWithVolume(
        [(100m, 100m), (101m, 100m), (102m, 100m), (103m, 100m), (104m, 100m), (105m, 100m),
         (106m, 100m), (107m, 100m), (108m, 100m), (110m, 100m), (111m, 100m), (110.3m, 100m), (112m, 200m)]);

    private static MarketRegimeClassification BreakoutRegime(decimal confidence = 0.8m) =>
        new(MarketRegime.Breakout, SignalDirection.Bullish, Percentage.Create(confidence), Now, "Breakout per test fixture.");

    private static StrategyContext Context(List<Candle> candles, MarketRegimeClassification? regime, Dictionary<string, string> parameters) =>
        new(BtcUsdt, candles, [], null, regime, parameters, Now);

    [Fact]
    public void Evaluate_MomentumSetup_ProposesABuyIntent()
    {
        var strategy = new BreakoutMomentumStrategy();
        StrategyContext context = Context(MomentumCandles(), BreakoutRegime(), MomentumParameters);

        IReadOnlyList<TradeIntent> intents = strategy.Evaluate(context);

        intents.Should().ContainSingle();
        intents[0].Side.Should().Be(TradeSide.Buy);
        intents[0].Rationale.Should().Contain("Momentum");
    }

    [Fact]
    public void Evaluate_BreakoutSetup_ProposesABuyIntent()
    {
        var strategy = new BreakoutMomentumStrategy();
        StrategyContext context = Context(BreakoutCandles(), BreakoutRegime(), BreakoutParameters);

        IReadOnlyList<TradeIntent> intents = strategy.Evaluate(context);

        intents.Should().ContainSingle();
        intents[0].Rationale.Should().Contain("Breakout");
    }

    [Fact]
    public void Evaluate_RetestSetup_ProposesABuyIntent()
    {
        var strategy = new BreakoutMomentumStrategy();
        StrategyContext context = Context(RetestCandles(), BreakoutRegime(), RetestParameters);

        IReadOnlyList<TradeIntent> intents = strategy.Evaluate(context);

        intents.Should().ContainSingle();
        intents[0].Rationale.Should().Contain("Retest");
    }

    [Fact]
    public void Evaluate_RegimeNotBreakoutOrTrending_ReturnsEmpty()
    {
        var strategy = new BreakoutMomentumStrategy();
        MarketRegimeClassification ranging = new(MarketRegime.Ranging, null, Percentage.Create(0.8m), Now, "Ranging.");

        strategy.Evaluate(Context(MomentumCandles(), ranging, MomentumParameters)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_MissingRegime_ReturnsEmpty()
    {
        var strategy = new BreakoutMomentumStrategy();

        strategy.Evaluate(Context(MomentumCandles(), null, MomentumParameters)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_RegimeConfidenceBelowMinimum_ReturnsEmpty()
    {
        var strategy = new BreakoutMomentumStrategy();

        strategy.Evaluate(Context(MomentumCandles(), BreakoutRegime(confidence: 0.1m), MomentumParameters)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_NeutralDirection_ReturnsEmpty()
    {
        var strategy = new BreakoutMomentumStrategy();
        MarketRegimeClassification neutral = new(MarketRegime.Breakout, SignalDirection.Neutral, Percentage.Create(0.8m), Now, "Neutral.");

        strategy.Evaluate(Context(MomentumCandles(), neutral, MomentumParameters)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_InsufficientVolume_ReturnsEmpty()
    {
        var strategy = new BreakoutMomentumStrategy();
        List<Candle> uniformVolume = CandleFixture.FromClosesWithVolume(
            [(100m, 100m), (101m, 100m), (102m, 100m), (103m, 100m), (104m, 100m), (105m, 100m),
             (106m, 100m), (107m, 100m), (108m, 100m), (110m, 100m)]);

        strategy.Evaluate(Context(uniformVolume, BreakoutRegime(), MomentumParameters)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_RelativeStrengthDoesNotConfirm_ReturnsEmpty()
    {
        var strategy = new BreakoutMomentumStrategy();
        Dictionary<string, string> parameters = new(MomentumParameters) { ["MinimumBullishRsi"] = "101" };

        strategy.Evaluate(Context(MomentumCandles(), BreakoutRegime(), parameters)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_NotCompressed_ReturnsEmpty()
    {
        var strategy = new BreakoutMomentumStrategy();
        Dictionary<string, string> parameters = new(MomentumParameters) { ["MaxCompressionAtrMultiple"] = "0" };

        strategy.Evaluate(Context(MomentumCandles(), BreakoutRegime(), parameters)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_NoQualifyingSetup_ReturnsEmpty()
    {
        var strategy = new BreakoutMomentumStrategy();
        List<Candle> flat = CandleFixture.FromClosesWithVolume(Enumerable.Repeat((100m, 100m), 10).ToList());

        strategy.Evaluate(Context(flat, BreakoutRegime(), MomentumParameters)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_RewardToRiskBelowMinimum_ReturnsEmpty()
    {
        var strategy = new BreakoutMomentumStrategy();
        Dictionary<string, string> parameters = new(MomentumParameters) { ["MinimumRewardToRiskRatio"] = "100" };

        strategy.Evaluate(Context(MomentumCandles(), BreakoutRegime(), parameters)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_WithNullContext_Throws()
    {
        var strategy = new BreakoutMomentumStrategy();

        Action act = () => strategy.Evaluate(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Evaluate_EmptyCandles_ReturnsEmpty()
    {
        var strategy = new BreakoutMomentumStrategy();

        strategy.Evaluate(Context([], BreakoutRegime(), MomentumParameters)).Should().BeEmpty();
    }
}
