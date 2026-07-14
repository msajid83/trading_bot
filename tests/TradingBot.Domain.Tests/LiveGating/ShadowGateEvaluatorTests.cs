using TradingBot.Domain.Account;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Exchange;
using TradingBot.Domain.LiveGating;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.PaperTrading;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using TradingBot.Domain.Risk;
using TradingBot.Domain.Safety;
using TradingBot.Domain.Signals;
using TradingBot.Domain.Sizing;
using TradingBot.Domain.Tests.Indicators;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.LiveGating;

public sealed class ShadowGateEvaluatorTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Asset Usdt = Asset.Create("USDT");
    private static readonly Asset Btc = Asset.Create("BTC");
    private static readonly Instant EvaluatedAt = CandleFixture.At(3);

    private static TradeIntent ValidIntent() => TradeIntent.Create(
        "TestStrategy", BtcUsdt, TradeSide.Buy, Quantity.Create(1m), "Test rationale.", EvaluatedAt,
        Price.Create(100m), Price.Create(99m), Price.Create(102m));

    private static TradeIntent StaleIntent() => TradeIntent.Create(
        "TestStrategy", BtcUsdt, TradeSide.Buy, Quantity.Create(1m), "Old intent.",
        createdAtUtc: CandleFixture.At(-10), referencePrice: Price.Create(100m),
        stopLossPrice: Price.Create(99m), takeProfitPrice: Price.Create(102m));

    private static ExchangeSymbolInfo ValidSymbolInfo() => ExchangeSymbolInfo.Create(
        BtcUsdt, SymbolTradingStatus.Trading, Btc, 8, Usdt, 8, isSpotTradingAllowed: true,
        PriceFilter.Create(0.01m, 0m, 0m),
        LotSizeFilter.Create(0.0001m, 0m, 0m),
        NotionalFilter.Create(1m, 0m, applyMinToMarket: true, applyMaxToMarket: false));

    private static AccountSnapshot ValidAccount() => AccountSnapshot.Create(
        AccountPermissions.Create(canTrade: true, canWithdraw: false, canDeposit: true, []),
        [AccountBalance.Create(Usdt, free: 100_000m, locked: 0m), AccountBalance.Create(Btc, free: 10m, locked: 0m)],
        makerCommissionRate: 0.001m, takerCommissionRate: 0.001m, updateTimeUtc: EvaluatedAt);

    private static MarketRegimeClassification TrendingRegime() =>
        new(MarketRegime.Trending, SignalDirection.Bullish, Percentage.FromPercent(80m), EvaluatedAt, "Trending up.");

    private static TradingPolicy ValidPolicy() => TradingPolicy.Create(
        SafetyCeilings.Default, OperatingMode.LiveShadow, liveTradingEnabled: false, futuresEnabled: false,
        Percentage.FromPercent(2m), Percentage.FromPercent(5m), maxOpenPositions: 10, maxOrderNotional: 10_000m,
        allowedSymbols: [BtcUsdt]);

    private static PreTradeRiskContext BuildContext(TradeIntent intent) => new(
        intent, EvaluatedAt, BotOperationalState.Running, SafetyState.Normal, ValidPolicy(), SafetyCeilings.Default,
        PreTradeRiskParameters.Default, ValidSymbolInfo(), ValidAccount(), [OrderBookLevel.Create(99.99m, 10m)],
        [OrderBookLevel.Create(100.01m, 10m)], CandleFixture.FromCloses([100m, 100m, 100m]), null, TrendingRegime(), null, null, null);

    private static PositionSizingParameters SizingParameters() => PositionSizingParameters.Create(PositionSizingMethod.Fixed, fixedQuantity: 100m);

    private static ShadowDecisionRecord ApprovedRecord() =>
        ShadowDecisionEngine.Evaluate(BuildContext(ValidIntent()), 100_000m, ValidPolicy(), SafetyCeilings.Default, SizingParameters());

    private static ShadowDecisionRecord RejectedRecord() =>
        ShadowDecisionEngine.Evaluate(BuildContext(StaleIntent()), 100_000m, ValidPolicy(), SafetyCeilings.Default, SizingParameters());

    // ---- Normal ----

    [Fact]
    public void Evaluate_AllCriteriaSatisfied_Passes()
    {
        List<ShadowDecisionRecord> records = [.. Enumerable.Range(0, 10).Select(_ => ApprovedRecord())];
        ShadowGateCriteria criteria = ShadowGateCriteria.Create(minDecisionCount: 5, maxRejectionRate: Percentage.FromPercent(10m));

        ShadowGateResult result = ShadowGateEvaluator.Evaluate(records, criteria);

        result.Passed.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_TooFewDecisionsAndTooHighRejectionRate_ReportsBothFailures()
    {
        List<ShadowDecisionRecord> records = [ApprovedRecord(), RejectedRecord(), RejectedRecord()];
        ShadowGateCriteria criteria = ShadowGateCriteria.Create(minDecisionCount: 100, maxRejectionRate: Percentage.FromPercent(10m));

        ShadowGateResult result = ShadowGateEvaluator.Evaluate(records, criteria);

        result.Passed.Should().BeFalse();
        result.Reasons.Should().HaveCount(2);
    }

    // ---- Boundary ----

    [Fact]
    public void Evaluate_NoCriteriaConfigured_AlwaysPasses()
    {
        ShadowGateResult result = ShadowGateEvaluator.Evaluate([], ShadowGateCriteria.Create());

        result.Passed.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_RejectionRateExactlyAtMaximum_Passes()
    {
        List<ShadowDecisionRecord> records = [ApprovedRecord(), RejectedRecord()]; // 50% rejection
        ShadowGateCriteria criteria = ShadowGateCriteria.Create(maxRejectionRate: Percentage.FromPercent(50m));

        ShadowGateResult result = ShadowGateEvaluator.Evaluate(records, criteria);

        result.Passed.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_EmptyRecordsWithMaxRejectionRateConfigured_Passes()
    {
        ShadowGateCriteria criteria = ShadowGateCriteria.Create(maxRejectionRate: Percentage.FromPercent(0m));

        ShadowGateResult result = ShadowGateEvaluator.Evaluate([], criteria);

        result.Passed.Should().BeTrue("zero decisions means zero rejections — not a violation");
    }

    // ---- Failure ----

    [Fact]
    public void Evaluate_NullRecords_Throws()
    {
        Action act = () => ShadowGateEvaluator.Evaluate(null!, ShadowGateCriteria.Create());

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Evaluate_NullCriteria_Throws()
    {
        Action act = () => ShadowGateEvaluator.Evaluate([], null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ShadowGateCriteria_Create_NonPositiveMinDecisionCount_Throws()
    {
        Action act = () => ShadowGateCriteria.Create(minDecisionCount: 0);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ---- Concurrency ----

    [Fact]
    public void Evaluate_ManyParallelCalls_AllProduceEquivalentResults()
    {
        List<ShadowDecisionRecord> records = [ApprovedRecord(), ApprovedRecord(), RejectedRecord()];
        ShadowGateCriteria criteria = ShadowGateCriteria.Create(minDecisionCount: 2, maxRejectionRate: Percentage.FromPercent(50m));
        var results = new ShadowGateResult[20];

        Parallel.For(0, 20, i => results[i] = ShadowGateEvaluator.Evaluate(records, criteria));

        results.Should().AllSatisfy(r => r.Should().BeEquivalentTo(results[0]));
    }
}
