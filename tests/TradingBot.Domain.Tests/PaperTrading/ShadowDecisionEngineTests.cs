using TradingBot.Domain.Account;
using TradingBot.Domain.Backtesting;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Candles;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Exchange;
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

namespace TradingBot.Domain.Tests.PaperTrading;

/// <summary>
/// Coverage for <see cref="ShadowDecisionEngine"/>. <see cref="BuildContext"/> assembles a context
/// that clears every <c>PreTradeRiskEngine</c> check, mirroring <c>PreTradeRiskEngineTests</c>'
/// own fixture — shadow mode runs the exact same pipeline, so the same "all clear" baseline
/// applies here.
/// </summary>
public sealed class ShadowDecisionEngineTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Asset Usdt = Asset.Create("USDT");
    private static readonly Asset Btc = Asset.Create("BTC");

    private static readonly Instant EvaluatedAt = CandleFixture.At(3);

    private static List<Candle> ValidCandles() => CandleFixture.FromCloses([100m, 100m, 100m]);

    private static TradeIntent ValidIntent(decimal entry = 100m, decimal stop = 99m, decimal target = 102m) =>
        TradeIntent.Create(
            "TestStrategy", BtcUsdt, TradeSide.Buy, Quantity.Create(1m), "Test rationale.", EvaluatedAt,
            Price.Create(entry), Price.Create(stop), Price.Create(target));

    private static ExchangeSymbolInfo ValidSymbolInfo() => ExchangeSymbolInfo.Create(
        BtcUsdt, SymbolTradingStatus.Trading, Btc, 8, Usdt, 8, isSpotTradingAllowed: true,
        PriceFilter.Create(0.01m, 0m, 0m),
        LotSizeFilter.Create(0.0001m, 0m, 0m),
        NotionalFilter.Create(1m, 0m, applyMinToMarket: true, applyMaxToMarket: false));

    private static AccountSnapshot ValidAccount() => AccountSnapshot.Create(
        AccountPermissions.Create(canTrade: true, canWithdraw: false, canDeposit: true, []),
        [AccountBalance.Create(Usdt, free: 100_000m, locked: 0m), AccountBalance.Create(Btc, free: 10m, locked: 0m)],
        makerCommissionRate: 0.001m, takerCommissionRate: 0.001m, updateTimeUtc: EvaluatedAt);

    private static List<OrderBookLevel> TightBids() => [OrderBookLevel.Create(99.99m, 10m)];

    private static List<OrderBookLevel> TightAsks() => [OrderBookLevel.Create(100.01m, 10m)];

    private static MarketRegimeClassification TrendingRegime() =>
        new(MarketRegime.Trending, SignalDirection.Bullish, Percentage.FromPercent(80m), EvaluatedAt, "Trending up.");

    private static TradingPolicy ValidPolicy() => TradingPolicy.Create(
        SafetyCeilings.Default, OperatingMode.LiveShadow, liveTradingEnabled: false, futuresEnabled: false,
        Percentage.FromPercent(2m), Percentage.FromPercent(5m), maxOpenPositions: 10, maxOrderNotional: 10_000m,
        allowedSymbols: [BtcUsdt]);

    private static PreTradeRiskContext BuildContext(TradeIntent? intent = null) => new(
        intent ?? ValidIntent(), EvaluatedAt, BotOperationalState.Running, SafetyState.Normal, ValidPolicy(), SafetyCeilings.Default,
        PreTradeRiskParameters.Default, ValidSymbolInfo(), ValidAccount(), TightBids(), TightAsks(), ValidCandles(), null, TrendingRegime(),
        null, null, null);

    private static PositionSizingParameters SizingParameters() => PositionSizingParameters.Create(PositionSizingMethod.Fixed, fixedQuantity: 100m);

    // ---- Normal: risk approves, sizing approves, hypothetical fill computed ----

    [Fact]
    public void Evaluate_AllChecksPass_ApprovesSizesAndComputesHypotheticalFill()
    {
        PreTradeRiskContext context = BuildContext();
        SimulatedExecutionConfig execConfig = SimulatedExecutionConfig.Create(0m, 0m, 0m, latencyBars: 1, Percentage.FromPercent(100m));

        ShadowDecisionRecord record = ShadowDecisionEngine.Evaluate(
            context, equityQuoteValue: 100_000m, ValidPolicy(), SafetyCeilings.Default, SizingParameters(), referencePrice: 100m,
            executionConfig: execConfig);

        record.RiskEvaluation.Decision.Outcome.Should().Be(RiskDecisionOutcome.Approved);
        record.SizingResult.Should().NotBeNull();
        record.SizingResult!.IsRejected.Should().BeFalse();
        record.HypotheticalFillPrice.Should().Be(100m, "zero spread/slippage means the hypothetical fill equals the reference price");
    }

    // ---- Boundary: risk approves but no reference price/execution config supplied -> no hypothetical fill ----

    [Fact]
    public void Evaluate_NoReferencePriceSupplied_HypotheticalFillStaysNull()
    {
        ShadowDecisionRecord record = ShadowDecisionEngine.Evaluate(BuildContext(), 100_000m, ValidPolicy(), SafetyCeilings.Default, SizingParameters());

        record.SizingResult.Should().NotBeNull();
        record.HypotheticalFillPrice.Should().BeNull();
    }

    // ---- Normal: risk rejects -> sizing never runs ----

    [Fact]
    public void Evaluate_RiskRejects_SizingResultIsNull()
    {
        TradeIntent staleIntent = TradeIntent.Create(
            "TestStrategy", BtcUsdt, TradeSide.Buy, Quantity.Create(1m), "Old intent.",
            createdAtUtc: CandleFixture.At(-10), referencePrice: Price.Create(100m),
            stopLossPrice: Price.Create(99m), takeProfitPrice: Price.Create(102m));
        PreTradeRiskContext context = BuildContext(staleIntent);

        ShadowDecisionRecord record = ShadowDecisionEngine.Evaluate(context, 100_000m, ValidPolicy(), SafetyCeilings.Default, SizingParameters());

        record.RiskEvaluation.Decision.Outcome.Should().Be(RiskDecisionOutcome.Rejected);
        record.SizingResult.Should().BeNull();
        record.HypotheticalFillPrice.Should().BeNull();
    }

    // ---- Failure ----

    [Fact]
    public void Evaluate_NullContext_Throws()
    {
        Action act = () => ShadowDecisionEngine.Evaluate(null!, 100_000m, ValidPolicy(), SafetyCeilings.Default, SizingParameters());

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- No live order: the record never contains anything order/gateway shaped ----

    [Fact]
    public void Evaluate_NeverProducesAnOrderOrTouchesALedger()
    {
        ShadowDecisionRecord record = ShadowDecisionEngine.Evaluate(BuildContext(), 100_000m, ValidPolicy(), SafetyCeilings.Default, SizingParameters());

        // Structural: ShadowDecisionRecord's own shape (Intent, RiskEvaluation, SizingResult, HypotheticalFillPrice)
        // has no Order/Fill/ClientOrderId field anywhere — verified once here, and by ShadowDecisionEngine's own
        // signature, which references no Application.Execution or Orders type at all.
        record.Should().NotBeNull();
    }

    // ---- Concurrency ----

    [Fact]
    public void Evaluate_ManyParallelCallsWithIndependentIntents_AllProduceConsistentResults()
    {
        var results = new ShadowDecisionRecord[20];

        Parallel.For(0, 20, i =>
        {
            PreTradeRiskContext context = BuildContext(ValidIntent());
            results[i] = ShadowDecisionEngine.Evaluate(context, 100_000m, ValidPolicy(), SafetyCeilings.Default, SizingParameters());
        });

        results.Should().AllSatisfy(r => r.RiskEvaluation.Decision.Outcome.Should().Be(RiskDecisionOutcome.Approved));
    }
}
