using TradingBot.Domain.Candles;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using TradingBot.Domain.Signals;
using TradingBot.Domain.Strategies;
using TradingBot.Domain.Strategies.DollarCostAveraging;
using TradingBot.Domain.Tests.Indicators;
using TradingBot.Domain.Trading;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Strategies.DollarCostAveraging;

public sealed class DollarCostAveragingStrategyTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    private static readonly Dictionary<string, string> EnabledParameters = new()
    {
        ["EnableDca"] = "true",
        ["IntervalBars"] = "5",
        ["MaxPlannedEntries"] = "3",
    };

    private static List<Candle> Candles(int count) => CandleFixture.FromCloses(Enumerable.Repeat(100m, count).ToList());

    private static StrategyContext Context(
        int candleCount,
        Dictionary<string, string> parameters,
        MarketRegimeClassification? regime = null,
        List<OrderBookLevel>? bids = null,
        List<OrderBookLevel>? asks = null)
    {
        List<Candle> candles = Candles(candleCount);
        Instant evaluatedAtUtc = candles[^1].CloseTimeUtc;
        return new StrategyContext(BtcUsdt, candles, [], null, regime, parameters, evaluatedAtUtc, null, bids, asks);
    }

    [Fact]
    public void Evaluate_ScheduledBar_ProposesABuyIntent()
    {
        var strategy = new DollarCostAveragingStrategy();
        StrategyContext context = Context(5, EnabledParameters); // 5 % 5 == 0 -> entry 1

        IReadOnlyList<TradeIntent> intents = strategy.Evaluate(context);

        intents.Should().ContainSingle();
        intents[0].Side.Should().Be(TradeSide.Buy);
        intents[0].Rationale.Should().Contain("entry 1 of 3");
    }

    [Fact]
    public void Evaluate_DisabledByDefault_ReturnsEmpty()
    {
        var strategy = new DollarCostAveragingStrategy();
        Dictionary<string, string> parameters = new() { ["IntervalBars"] = "5", ["MaxPlannedEntries"] = "3" };

        strategy.Evaluate(Context(5, parameters)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_NotAScheduledBar_ReturnsEmpty()
    {
        var strategy = new DollarCostAveragingStrategy();

        strategy.Evaluate(Context(6, EnabledParameters)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_PlanExhausted_ReturnsEmpty()
    {
        var strategy = new DollarCostAveragingStrategy();

        // IntervalBars=5, MaxPlannedEntries=3 -> entries at 5,10,15 are valid; 20 would be entry 4.
        strategy.Evaluate(Context(20, EnabledParameters)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_AbnormalRegime_SkipsThisCycle()
    {
        var strategy = new DollarCostAveragingStrategy();
        Instant now = Candles(5)[^1].CloseTimeUtc;
        MarketRegimeClassification abnormal = new(MarketRegime.Abnormal, null, Percentage.Create(0.9m), now, "Abnormal.");

        strategy.Evaluate(Context(5, EnabledParameters, abnormal)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_SpreadTooWide_SkipsThisCycle()
    {
        var strategy = new DollarCostAveragingStrategy();
        List<OrderBookLevel> wideBids = [OrderBookLevel.Create(90m, 1m)];
        List<OrderBookLevel> wideAsks = [OrderBookLevel.Create(110m, 1m)];

        strategy.Evaluate(Context(5, EnabledParameters, bids: wideBids, asks: wideAsks)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_NoOrderBookData_StillProposes()
    {
        // Unlike scalping, DCA does not require order-book data - a missing spread simply skips
        // the (optional) cost check rather than failing the whole cycle closed.
        var strategy = new DollarCostAveragingStrategy();

        strategy.Evaluate(Context(5, EnabledParameters, bids: null, asks: null)).Should().ContainSingle();
    }

    [Fact]
    public void Evaluate_QuantityIsFixedAcrossEntries_AntiMartingaleCheck()
    {
        var strategy = new DollarCostAveragingStrategy();

        TradeIntent firstEntry = strategy.Evaluate(Context(5, EnabledParameters)).Should().ContainSingle().Subject;
        TradeIntent secondEntry = strategy.Evaluate(Context(10, EnabledParameters)).Should().ContainSingle().Subject;

        firstEntry.RequestedQuantity.Should().Be(secondEntry.RequestedQuantity);
    }

    [Fact]
    public void Evaluate_WithNullContext_Throws()
    {
        var strategy = new DollarCostAveragingStrategy();

        Action act = () => strategy.Evaluate(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Evaluate_EmptyCandles_ReturnsEmpty()
    {
        var strategy = new DollarCostAveragingStrategy();
        var context = new StrategyContext(BtcUsdt, [], [], null, null, EnabledParameters, CandleFixture.At(0));

        strategy.Evaluate(context).Should().BeEmpty();
    }
}
