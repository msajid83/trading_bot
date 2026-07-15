using TradingBot.Domain.Futures;
using TradingBot.Domain.Risk;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Futures;

public sealed class FuturesPreTradeRiskEngineTests
{
    private static readonly Instant Now = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    private static FuturesOrderRequest ValidRequest(bool reduceOnly = false, decimal? expectedGrossEdgeBasisPoints = 50m) =>
        FuturesOrderRequest.Create(
            BtcUsdt, TradeSide.Buy, Quantity.Create(0.1m), leverage: 5, MarginType.Isolated, reduceOnly,
            referencePrice: 50_000m, expectedGrossEdgeBasisPoints, expectedHoldingPeriods: 1);

    private static FuturesAccountSnapshot HealthyAccount() =>
        FuturesAccountSnapshot.Create(true, 10_000m, 10_000m, 0m, 100m, 9_900m, [], Now);

    private static MarkPriceSample ValidMarkPrice(decimal fundingRate = 0.0001m) =>
        MarkPriceSample.Create(BtcUsdt, 50_000m, 50_000m, 0m, fundingRate, Now, Now);

    private static FuturesPreTradeRiskContext ValidContext(
        FuturesOrderRequest? request = null, SafetyState safetyState = SafetyState.Normal,
        bool futuresTradingPermitted = true, PositionMode positionMode = PositionMode.OneWay,
        FuturesRiskParameters? parameters = null, FuturesAccountSnapshot? account = null, MarkPriceSample? markPrice = null) =>
        new(
            request ?? ValidRequest(), Now, safetyState, futuresTradingPermitted, positionMode,
            parameters ?? FuturesRiskParameters.Default, account ?? HealthyAccount(), markPrice ?? ValidMarkPrice());

    // ---- Normal ----

    [Fact]
    public void Evaluate_AllChecksPass_Approves()
    {
        FuturesPreTradeRiskEvaluation evaluation = FuturesPreTradeRiskEngine.Evaluate(ValidContext());

        evaluation.Decision.Outcome.Should().Be(RiskDecisionOutcome.Approved);
        evaluation.Outcomes.Should().HaveCount(6);
        evaluation.Outcomes.Should().OnlyContain(o => o.Passed);
    }

    // ---- Permission check ----

    [Fact]
    public void Evaluate_FuturesTradingNotPermitted_Rejects()
    {
        FuturesPreTradeRiskEvaluation evaluation = FuturesPreTradeRiskEngine.Evaluate(ValidContext(futuresTradingPermitted: false));

        evaluation.Decision.Outcome.Should().Be(RiskDecisionOutcome.Rejected);
        evaluation.Decision.Reasons.Should().Contain(FuturesRiskRejectionReason.FuturesTradingNotPermitted);
    }

    [Fact]
    public void Evaluate_HedgePositionMode_Rejects()
    {
        FuturesPreTradeRiskEvaluation evaluation = FuturesPreTradeRiskEngine.Evaluate(ValidContext(positionMode: PositionMode.Hedge));

        evaluation.Decision.Reasons.Should().Contain(FuturesRiskRejectionReason.PositionModeNotOneWay);
    }

    [Fact]
    public void Evaluate_CrossMarginRequest_Rejects()
    {
        FuturesOrderRequest crossRequest = FuturesOrderRequest.Create(
            BtcUsdt, TradeSide.Buy, Quantity.Create(0.1m), 5, MarginType.Cross, false, 50_000m, 50m, 1);

        FuturesPreTradeRiskEvaluation evaluation = FuturesPreTradeRiskEngine.Evaluate(ValidContext(request: crossRequest));

        evaluation.Decision.Reasons.Should().Contain(FuturesRiskRejectionReason.MarginTypeNotIsolated);
    }

    // ---- SafetyState / reduce-only exits ----

    [Fact]
    public void Evaluate_DegradedSafetyStateNonReduceOnly_Rejects()
    {
        FuturesPreTradeRiskEvaluation evaluation = FuturesPreTradeRiskEngine.Evaluate(ValidContext(safetyState: SafetyState.Degraded));

        evaluation.Decision.Reasons.Should().Contain(FuturesRiskRejectionReason.ReduceOnlyRequired);
    }

    [Fact]
    public void Evaluate_DegradedSafetyStateReduceOnly_Approves()
    {
        FuturesOrderRequest reduceOnlyRequest = ValidRequest(reduceOnly: true, expectedGrossEdgeBasisPoints: null);

        FuturesPreTradeRiskEvaluation evaluation = FuturesPreTradeRiskEngine.Evaluate(
            ValidContext(request: reduceOnlyRequest, safetyState: SafetyState.Halted));

        evaluation.Decision.Outcome.Should().Be(RiskDecisionOutcome.Approved, "reduce-only orders are the escape valve during a degraded safety state");
    }

    // ---- Leverage ----

    [Fact]
    public void Evaluate_LeverageExceedsCap_Rejects()
    {
        FuturesOrderRequest highLeverageRequest = FuturesOrderRequest.Create(
            BtcUsdt, TradeSide.Buy, Quantity.Create(0.1m), 50, MarginType.Isolated, false, 50_000m, 50m, 1);

        FuturesPreTradeRiskEvaluation evaluation = FuturesPreTradeRiskEngine.Evaluate(ValidContext(request: highLeverageRequest));

        evaluation.Decision.Reasons.Should().Contain(FuturesRiskRejectionReason.ExceedsLeverageLimit);
    }

    [Fact]
    public void Evaluate_LeverageAtExactCap_Passes()
    {
        FuturesOrderRequest atCapRequest = FuturesOrderRequest.Create(
            BtcUsdt, TradeSide.Buy, Quantity.Create(0.1m), FuturesRiskParameters.Default.MaxLeverage, MarginType.Isolated, false, 50_000m, 50m, 1);

        FuturesPreTradeRiskEvaluation evaluation = FuturesPreTradeRiskEngine.Evaluate(ValidContext(request: atCapRequest));

        evaluation.Outcomes.Single(o => o.Kind == FuturesRiskCheckKind.Leverage).Passed.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_ExcessiveLeverageReduceOnly_ExemptFromLeverageCheck()
    {
        FuturesOrderRequest highLeverageReduceOnly = FuturesOrderRequest.Create(
            BtcUsdt, TradeSide.Sell, Quantity.Create(0.1m), 50, MarginType.Isolated, true, 50_000m, null, 1);

        FuturesPreTradeRiskEvaluation evaluation = FuturesPreTradeRiskEngine.Evaluate(ValidContext(request: highLeverageReduceOnly));

        evaluation.Outcomes.Single(o => o.Kind == FuturesRiskCheckKind.Leverage).Passed.Should().BeTrue();
    }

    // ---- Liquidation distance ----

    [Fact]
    public void Evaluate_LiquidationTooClose_Rejects()
    {
        FuturesRiskParameters strictParameters = FuturesRiskParameters.Create(
            50, Percentage.FromPercent(90m), Percentage.FromPercent(50m), Percentage.FromPercent(0.5m), 0m);
        FuturesOrderRequest highLeverageRequest = FuturesOrderRequest.Create(
            BtcUsdt, TradeSide.Buy, Quantity.Create(0.1m), 50, MarginType.Isolated, false, 50_000m, 50m, 1);

        FuturesPreTradeRiskEvaluation evaluation = FuturesPreTradeRiskEngine.Evaluate(
            ValidContext(request: highLeverageRequest, parameters: strictParameters));

        evaluation.Decision.Reasons.Should().Contain(FuturesRiskRejectionReason.LiquidationDistanceTooClose);
    }

    // ---- Maintenance margin ----

    [Fact]
    public void Evaluate_MaintenanceMarginBreach_RejectsUnlessReduceOnly()
    {
        FuturesAccountSnapshot dangerousAccount = FuturesAccountSnapshot.Create(true, 10_000m, 1_000m, -9_000m, 600m, 0m, [], Now);

        FuturesPreTradeRiskEvaluation rejected = FuturesPreTradeRiskEngine.Evaluate(ValidContext(account: dangerousAccount));
        rejected.Decision.Reasons.Should().Contain(FuturesRiskRejectionReason.MaintenanceMarginBreach);

        FuturesOrderRequest reduceOnlyRequest = ValidRequest(reduceOnly: true, expectedGrossEdgeBasisPoints: null);
        FuturesPreTradeRiskEvaluation approved = FuturesPreTradeRiskEngine.Evaluate(ValidContext(request: reduceOnlyRequest, account: dangerousAccount));
        approved.Decision.Outcome.Should().Be(RiskDecisionOutcome.Approved);
    }

    [Fact]
    public void Evaluate_NoAccountSnapshot_RejectsAsDataUnavailable()
    {
        var context = new FuturesPreTradeRiskContext(
            ValidRequest(), Now, SafetyState.Normal, true, PositionMode.OneWay, FuturesRiskParameters.Default,
            Account: null, MarkPrice: ValidMarkPrice());

        FuturesPreTradeRiskEvaluation evaluation = FuturesPreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(FuturesRiskRejectionReason.DataUnavailable);
    }

    // ---- Funding-aware edge ----

    [Fact]
    public void Evaluate_NegativeFundingAdjustedEdge_Rejects()
    {
        FuturesOrderRequest lowEdgeRequest = FuturesOrderRequest.Create(
            BtcUsdt, TradeSide.Buy, Quantity.Create(0.1m), 5, MarginType.Isolated, false, 50_000m, expectedGrossEdgeBasisPoints: 1m, expectedHoldingPeriods: 10);
        MarkPriceSample highFunding = ValidMarkPrice(fundingRate: 0.001m);

        FuturesPreTradeRiskEvaluation evaluation = FuturesPreTradeRiskEngine.Evaluate(
            ValidContext(request: lowEdgeRequest, markPrice: highFunding));

        evaluation.Decision.Reasons.Should().Contain(FuturesRiskRejectionReason.NegativeFundingAdjustedEdge);
    }

    [Fact]
    public void Evaluate_MissingExpectedEdgeNonReduceOnly_RejectsAsDataUnavailable()
    {
        FuturesOrderRequest noEdgeRequest = ValidRequest(expectedGrossEdgeBasisPoints: null);

        FuturesPreTradeRiskEvaluation evaluation = FuturesPreTradeRiskEngine.Evaluate(ValidContext(request: noEdgeRequest));

        evaluation.Decision.Reasons.Should().Contain(FuturesRiskRejectionReason.DataUnavailable);
    }

    [Fact]
    public void Evaluate_NoMarkPriceNonReduceOnly_RejectsAsDataUnavailable()
    {
        var context = new FuturesPreTradeRiskContext(
            ValidRequest(), Now, SafetyState.Normal, true, PositionMode.OneWay, FuturesRiskParameters.Default,
            Account: HealthyAccount(), MarkPrice: null);

        FuturesPreTradeRiskEvaluation evaluation = FuturesPreTradeRiskEngine.Evaluate(context);

        evaluation.Decision.Reasons.Should().Contain(FuturesRiskRejectionReason.DataUnavailable);
    }

    // ---- Multiple simultaneous failures ----

    [Fact]
    public void Evaluate_MultipleFailures_ReportsEveryFailure()
    {
        FuturesOrderRequest badRequest = FuturesOrderRequest.Create(
            BtcUsdt, TradeSide.Buy, Quantity.Create(0.1m), 100, MarginType.Cross, false, 50_000m, null, 1);

        FuturesPreTradeRiskEvaluation evaluation = FuturesPreTradeRiskEngine.Evaluate(
            ValidContext(request: badRequest, futuresTradingPermitted: false, safetyState: SafetyState.Halted, account: null, markPrice: null));

        evaluation.Decision.Outcome.Should().Be(RiskDecisionOutcome.Rejected);
        evaluation.Decision.Reasons.Should().HaveCountGreaterThan(1);
    }

    // ---- Failure ----

    [Fact]
    public void Evaluate_NullContext_Throws()
    {
        Action act = () => FuturesPreTradeRiskEngine.Evaluate(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- Concurrency ----

    [Fact]
    public void Evaluate_ManyParallelCalls_AllProduceEquivalentResults()
    {
        FuturesPreTradeRiskContext context = ValidContext();
        var results = new FuturesPreTradeRiskEvaluation[20];

        Parallel.For(0, 20, i => results[i] = FuturesPreTradeRiskEngine.Evaluate(context));

        results.Should().AllSatisfy(r => r.Decision.Outcome.Should().Be(results[0].Decision.Outcome));
    }
}
