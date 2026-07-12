using TradingBot.Domain.Candles;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using TradingBot.Domain.Signals;
using TradingBot.Domain.Strategies;
using TradingBot.Domain.Strategies.Scalping;
using TradingBot.Domain.Tests.Indicators;
using TradingBot.Domain.Trading;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Strategies.Scalping;

public sealed class ScalpingStrategyTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    // Strictly decreasing closes -> RSI is always exactly 0 (no gains at all, matching
    // Indicators.RelativeStrengthIndexTests precedent), which is <= the default oversold
    // threshold of 20, triggering a Buy.
    private static List<Candle> OversoldCandles() => CandleFixture.FromCloses([110m, 109m, 108m, 107m, 106m, 105m, 104m]);

    private static readonly Instant LastCandleClose = CandleFixture.At(7); // FromCloses' 7th candle (index 6) closes at minute 7

    private static readonly Dictionary<string, string> EnabledParameters = new()
    {
        ["EnableScalping"] = "true",
        ["RsiPeriod"] = "5",
        ["AtrPeriod"] = "5",
    };

    private static List<OrderBookLevel> TightBids() => [OrderBookLevel.Create(103.99m, 1m)];

    private static List<OrderBookLevel> TightAsks() => [OrderBookLevel.Create(104.01m, 1m)];

    private static StrategyContext Context(
        List<Candle> candles,
        Dictionary<string, string> parameters,
        List<OrderBookLevel>? bids,
        List<OrderBookLevel>? asks,
        MarketRegimeClassification? regime = null,
        Instant? evaluatedAtUtc = null) =>
        new(BtcUsdt, candles, [], null, regime, parameters, evaluatedAtUtc ?? LastCandleClose, null, bids, asks);

    [Fact]
    public void Evaluate_OversoldWithTightSpread_ProposesABuyIntent()
    {
        var strategy = new ScalpingStrategy();
        StrategyContext context = Context(OversoldCandles(), EnabledParameters, TightBids(), TightAsks());

        IReadOnlyList<TradeIntent> intents = strategy.Evaluate(context);

        intents.Should().ContainSingle();
        intents[0].Side.Should().Be(TradeSide.Buy);
    }

    [Fact]
    public void Evaluate_DisabledByDefault_ReturnsEmpty()
    {
        var strategy = new ScalpingStrategy();
        Dictionary<string, string> parameters = new() { ["RsiPeriod"] = "5", ["AtrPeriod"] = "5" }; // no EnableScalping override
        StrategyContext context = Context(OversoldCandles(), parameters, TightBids(), TightAsks());

        strategy.Evaluate(context).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_ExplicitlyDisabled_ReturnsEmpty()
    {
        var strategy = new ScalpingStrategy();
        Dictionary<string, string> parameters = new(EnabledParameters) { ["EnableScalping"] = "false" };
        StrategyContext context = Context(OversoldCandles(), parameters, TightBids(), TightAsks());

        strategy.Evaluate(context).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_StaleData_ReturnsEmpty()
    {
        var strategy = new ScalpingStrategy();
        StrategyContext context = Context(
            OversoldCandles(), EnabledParameters, TightBids(), TightAsks(), evaluatedAtUtc: CandleFixture.At(700));

        strategy.Evaluate(context).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_AbnormalRegime_ReturnsEmpty()
    {
        var strategy = new ScalpingStrategy();
        MarketRegimeClassification abnormal = new(MarketRegime.Abnormal, null, Percentage.Create(0.9m), LastCandleClose, "Abnormal.");
        StrategyContext context = Context(OversoldCandles(), EnabledParameters, TightBids(), TightAsks(), abnormal);

        strategy.Evaluate(context).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_NoOrderBookData_ReturnsEmpty()
    {
        var strategy = new ScalpingStrategy();
        StrategyContext context = Context(OversoldCandles(), EnabledParameters, null, null);

        strategy.Evaluate(context).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_SpreadTooWide_ReturnsEmpty()
    {
        var strategy = new ScalpingStrategy();
        List<OrderBookLevel> wideBids = [OrderBookLevel.Create(100m, 1m)];
        List<OrderBookLevel> wideAsks = [OrderBookLevel.Create(108m, 1m)];
        StrategyContext context = Context(OversoldCandles(), EnabledParameters, wideBids, wideAsks);

        strategy.Evaluate(context).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_InsufficientTopOfBookVolume_ReturnsEmpty()
    {
        var strategy = new ScalpingStrategy();
        Dictionary<string, string> parameters = new(EnabledParameters) { ["MinimumTopOfBookVolume"] = "1000" };
        StrategyContext context = Context(OversoldCandles(), parameters, TightBids(), TightAsks());

        strategy.Evaluate(context).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_RsiNotExtreme_ReturnsEmpty()
    {
        var strategy = new ScalpingStrategy();
        List<Candle> flat = CandleFixture.FromCloses([104m, 104m, 104m, 104m, 104m, 104m, 104m]);
        StrategyContext context = Context(flat, EnabledParameters, TightBids(), TightAsks());

        strategy.Evaluate(context).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_RewardToRiskBelowMinimum_ReturnsEmpty()
    {
        var strategy = new ScalpingStrategy();
        Dictionary<string, string> parameters = new(EnabledParameters) { ["MinimumRewardToRiskRatio"] = "100" };
        StrategyContext context = Context(OversoldCandles(), parameters, TightBids(), TightAsks());

        strategy.Evaluate(context).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_RequestedQuantityAboveMax_IsBoundedByMaxPositionQuantity()
    {
        var strategy = new ScalpingStrategy();
        Dictionary<string, string> parameters = new(EnabledParameters)
        {
            ["RequestedQuantity"] = "50",
            ["MaxPositionQuantity"] = "2",
        };
        StrategyContext context = Context(OversoldCandles(), parameters, TightBids(), TightAsks());

        IReadOnlyList<TradeIntent> intents = strategy.Evaluate(context);

        intents.Should().ContainSingle();
        intents[0].RequestedQuantity.Value.Should().Be(2m);
    }

    [Fact]
    public void Evaluate_WithNullContext_Throws()
    {
        var strategy = new ScalpingStrategy();

        Action act = () => strategy.Evaluate(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Evaluate_EmptyCandles_ReturnsEmpty()
    {
        var strategy = new ScalpingStrategy();
        StrategyContext context = Context([], EnabledParameters, TightBids(), TightAsks());

        strategy.Evaluate(context).Should().BeEmpty();
    }
}
