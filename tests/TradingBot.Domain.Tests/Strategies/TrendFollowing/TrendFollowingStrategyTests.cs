using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using TradingBot.Domain.Signals;
using TradingBot.Domain.Strategies;
using TradingBot.Domain.Strategies.TrendFollowing;
using TradingBot.Domain.Tests.Indicators;
using TradingBot.Domain.Trading;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Strategies.TrendFollowing;

public sealed class TrendFollowingStrategyTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Instant Now = CandleFixture.At(100);

    private static readonly Dictionary<string, string> SmallPeriodParameters = new()
    {
        ["EmaPeriod"] = "3",
        ["AtrPeriod"] = "3",
        ["SwingLookback"] = "1",
        ["ContinuationRecencyBars"] = "3",
        ["HigherTimeframeLookback"] = "2",
    };

    // Uptrend closes with a final bar dipping to the EMA and closing back above it.
    private static List<Candle> PullbackCandles() =>
    [
        CandleFixture.MakeCandle(0, 100m, 100m, 100m, 100m),
        CandleFixture.MakeCandle(1, 101m, 101m, 101m, 101m),
        CandleFixture.MakeCandle(2, 102m, 102m, 102m, 102m),
        CandleFixture.MakeCandle(3, 103m, 103m, 103m, 103m),
        CandleFixture.MakeCandle(4, 104m, 104m, 104m, 104m),
        CandleFixture.MakeCandle(5, 104m, 106m, 103m, 105m), // Low(103) <= EMA(104), Close(105) > EMA
    ];

    // A swing high at idx2 (105), later broken bullishly by idx5 (110); the last bar does not
    // touch the EMA, so only the continuation path can fire.
    private static List<Candle> ContinuationCandles() =>
        CandleFixture.FromCloses([100m, 100m, 105m, 100m, 100m, 110m]);

    private static List<Candle> BullishHigherTimeframeCandles() => CandleFixture.FromCloses([100m, 102m, 104m, 106m]);

    private static MarketRegimeClassification TrendingRegime(SignalDirection direction = SignalDirection.Bullish, decimal confidence = 0.8m) =>
        new(MarketRegime.Trending, direction, Percentage.Create(confidence), Now, "Trending per test fixture.");

    private static StrategyContext Context(
        List<Candle> candles,
        MarketRegimeClassification? regime,
        List<Candle>? higherTimeframeCandles,
        Dictionary<string, string>? parameters = null) =>
        new(BtcUsdt, candles, [], null, regime, parameters ?? SmallPeriodParameters, Now, higherTimeframeCandles);

    [Fact]
    public void Evaluate_PullbackSetup_ProposesABuyIntent()
    {
        var strategy = new TrendFollowingStrategy();
        StrategyContext context = Context(PullbackCandles(), TrendingRegime(), BullishHigherTimeframeCandles());

        IReadOnlyList<TradeIntent> intents = strategy.Evaluate(context);

        intents.Should().ContainSingle();
        intents[0].Side.Should().Be(TradeSide.Buy);
        intents[0].Rationale.Should().Contain("Pullback");
    }

    [Fact]
    public void Evaluate_ContinuationSetup_ProposesABuyIntent()
    {
        var strategy = new TrendFollowingStrategy();
        StrategyContext context = Context(ContinuationCandles(), TrendingRegime(), BullishHigherTimeframeCandles());

        IReadOnlyList<TradeIntent> intents = strategy.Evaluate(context);

        intents.Should().ContainSingle();
        intents[0].Rationale.Should().Contain("Continuation");
    }

    [Fact]
    public void Evaluate_RegimeNotTrending_ReturnsEmpty()
    {
        var strategy = new TrendFollowingStrategy();
        MarketRegimeClassification ranging = new(MarketRegime.Ranging, null, Percentage.Create(0.8m), Now, "Ranging.");
        StrategyContext context = Context(PullbackCandles(), ranging, BullishHigherTimeframeCandles());

        strategy.Evaluate(context).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_MissingRegime_ReturnsEmpty()
    {
        var strategy = new TrendFollowingStrategy();
        StrategyContext context = Context(PullbackCandles(), null, BullishHigherTimeframeCandles());

        strategy.Evaluate(context).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_RegimeConfidenceBelowMinimum_ReturnsEmpty()
    {
        var strategy = new TrendFollowingStrategy();
        StrategyContext context = Context(PullbackCandles(), TrendingRegime(confidence: 0.1m), BullishHigherTimeframeCandles());

        strategy.Evaluate(context).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_NeutralTrendDirection_ReturnsEmpty()
    {
        var strategy = new TrendFollowingStrategy();
        StrategyContext context = Context(PullbackCandles(), TrendingRegime(SignalDirection.Neutral), BullishHigherTimeframeCandles());

        strategy.Evaluate(context).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_MissingHigherTimeframeCandles_ReturnsEmpty()
    {
        var strategy = new TrendFollowingStrategy();
        StrategyContext context = Context(PullbackCandles(), TrendingRegime(), higherTimeframeCandles: null);

        strategy.Evaluate(context).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_HigherTimeframeDirectionDisagrees_ReturnsEmpty()
    {
        var strategy = new TrendFollowingStrategy();
        List<Candle> bearishHtf = CandleFixture.FromCloses([106m, 104m, 102m, 100m]);
        StrategyContext context = Context(PullbackCandles(), TrendingRegime(), bearishHtf);

        strategy.Evaluate(context).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_NoPullbackOrContinuationSetup_ReturnsEmpty()
    {
        var strategy = new TrendFollowingStrategy();
        List<Candle> flat = CandleFixture.FromCloses([100m, 100m, 100m, 100m, 100m, 100m]);
        StrategyContext context = Context(flat, TrendingRegime(), BullishHigherTimeframeCandles());

        strategy.Evaluate(context).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_RewardToRiskBelowMinimum_ReturnsEmpty()
    {
        var strategy = new TrendFollowingStrategy();
        Dictionary<string, string> parameters = new(SmallPeriodParameters) { ["MinimumRewardToRiskRatio"] = "100" };
        StrategyContext context = Context(PullbackCandles(), TrendingRegime(), BullishHigherTimeframeCandles(), parameters);

        strategy.Evaluate(context).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_BearishPullback_ProposesASellIntent()
    {
        var strategy = new TrendFollowingStrategy();
        List<Candle> downtrend =
        [
            CandleFixture.MakeCandle(0, 105m, 105m, 105m, 105m),
            CandleFixture.MakeCandle(1, 104m, 104m, 104m, 104m),
            CandleFixture.MakeCandle(2, 103m, 103m, 103m, 103m),
            CandleFixture.MakeCandle(3, 102m, 102m, 102m, 102m),
            CandleFixture.MakeCandle(4, 101m, 101m, 101m, 101m),
            CandleFixture.MakeCandle(5, 101m, 102m, 99m, 100m), // High(102) >= EMA, Close(100) < EMA
        ];
        List<Candle> bearishHtf = CandleFixture.FromCloses([106m, 104m, 102m, 100m]);

        IReadOnlyList<TradeIntent> intents = strategy.Evaluate(Context(downtrend, TrendingRegime(SignalDirection.Bearish), bearishHtf));

        intents.Should().ContainSingle();
        intents[0].Side.Should().Be(TradeSide.Sell);
    }

    [Fact]
    public void Evaluate_WithNullContext_Throws()
    {
        var strategy = new TrendFollowingStrategy();

        Action act = () => strategy.Evaluate(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Evaluate_EmptyCandles_ReturnsEmpty()
    {
        var strategy = new TrendFollowingStrategy();
        StrategyContext context = Context([], TrendingRegime(), BullishHigherTimeframeCandles());

        strategy.Evaluate(context).Should().BeEmpty();
    }
}
