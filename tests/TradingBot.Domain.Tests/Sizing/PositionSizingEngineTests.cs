using TradingBot.Domain.Configuration;
using TradingBot.Domain.Exchange;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Sizing;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Sizing;

/// <summary>
/// Coverage for <see cref="PositionSizingEngine"/>. <see cref="BuildContext"/> assembles a
/// context that computes a clean, unconstrained 200-unit fixed-fractional size (2% of 100,000
/// equity risked over a 10-unit stop distance); every other test perturbs exactly one input to
/// isolate the method or limit under test.
/// </summary>
public sealed class PositionSizingEngineTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Symbol EthUsdt = Symbol.Create("ETHUSDT");
    private static readonly Asset Usdt = Asset.Create("USDT");
    private static readonly Asset Btc = Asset.Create("BTC");
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static TradeIntent ValidIntent(decimal entry = 100m, decimal stop = 90m, decimal requestedQuantity = 1000m) =>
        TradeIntent.Create(
            "TestStrategy", BtcUsdt, TradeSide.Buy, Quantity.Create(requestedQuantity), "Test rationale.", At,
            Price.Create(entry), Price.Create(stop), Price.Create(entry + ((entry - stop) * 2)));

    private static TradingPolicy ValidPolicy(int maxOpenPositions = 10) => TradingPolicy.Create(
        SafetyCeilings.Default, OperatingMode.Simulation, liveTradingEnabled: false, futuresEnabled: false,
        Percentage.FromPercent(2m), Percentage.FromPercent(5m), maxOpenPositions, maxOrderNotional: 50_000m,
        allowedSymbols: [BtcUsdt, EthUsdt]);

    private static ExchangeSymbolInfo ValidSymbolInfo() => ExchangeSymbolInfo.Create(
        BtcUsdt, SymbolTradingStatus.Trading, Btc, 8, Usdt, 8, isSpotTradingAllowed: true,
        PriceFilter.Create(0.01m, 0m, 0m),
        LotSizeFilter.Create(0.0001m, 0m, 0m),
        NotionalFilter.Create(1m, 0m, applyMinToMarket: true, applyMaxToMarket: false));

    private static PositionSizingParameters FixedFractionalParameters(
        Percentage? maxPortfolio = null, Percentage? maxSymbol = null, Percentage? maxQuoteAsset = null, Percentage? maxCorrelated = null) =>
        PositionSizingParameters.Create(
            PositionSizingMethod.FixedFractional,
            maxPortfolioExposurePercent: maxPortfolio,
            maxSymbolExposurePercent: maxSymbol,
            maxQuoteAssetExposurePercent: maxQuoteAsset,
            maxCorrelatedExposurePercent: maxCorrelated);

    private static PositionSizingContext BuildContext(
        TradeIntent? intent = null,
        PositionSizingParameters? parameters = null,
        decimal equityQuoteValue = 100_000m,
        TradingPolicy? policy = null,
        ExchangeSymbolInfo? symbolInfo = null,
        decimal? atrValue = null,
        string? correlationGroup = null,
        IReadOnlyList<ExistingExposure>? openPositions = null,
        bool includeSymbolInfo = true) => new(
            intent ?? ValidIntent(),
            equityQuoteValue,
            policy ?? ValidPolicy(),
            SafetyCeilings.Default,
            parameters ?? FixedFractionalParameters(),
            includeSymbolInfo ? symbolInfo ?? ValidSymbolInfo() : null,
            atrValue,
            correlationGroup,
            openPositions);

    // ---- Normal path / methods ----

    [Fact]
    public void Determine_FixedFractional_ComputesExpectedQuantity()
    {
        PositionSizingResult result = PositionSizingEngine.Determine(BuildContext());

        result.IsRejected.Should().BeFalse();
        result.ApprovedQuantity!.Value.Value.Should().Be(200m);
        result.LimitingFactors.Should().BeEmpty();
    }

    [Fact]
    public void Determine_FixedMethod_ReturnsConfiguredFixedQuantity()
    {
        PositionSizingParameters parameters = PositionSizingParameters.Create(PositionSizingMethod.Fixed, fixedQuantity: 5m);
        PositionSizingResult result = PositionSizingEngine.Determine(BuildContext(parameters: parameters));

        result.IsRejected.Should().BeFalse();
        result.ApprovedQuantity!.Value.Value.Should().Be(5m);
    }

    [Fact]
    public void Determine_EquityPercentMethod_ComputesExpectedQuantity()
    {
        // 10% of 100,000 equity = 10,000 notional / 100 price = 100 units.
        PositionSizingParameters parameters = PositionSizingParameters.Create(
            PositionSizingMethod.EquityPercent, equityPercent: Percentage.FromPercent(10m));
        PositionSizingResult result = PositionSizingEngine.Determine(BuildContext(parameters: parameters));

        result.IsRejected.Should().BeFalse();
        result.ApprovedQuantity!.Value.Value.Should().Be(100m);
    }

    [Fact]
    public void Determine_VolatilityMethod_ComputesExpectedQuantity()
    {
        // riskAmount = 100,000 * 2% = 2,000; riskPerUnit = atr(5) * multiplier(2) = 10; quantity = 200.
        PositionSizingParameters parameters = PositionSizingParameters.Create(
            PositionSizingMethod.Volatility, volatilityAtrMultiplier: 2m);
        PositionSizingResult result = PositionSizingEngine.Determine(BuildContext(parameters: parameters, atrValue: 5m));

        result.IsRejected.Should().BeFalse();
        result.ApprovedQuantity!.Value.Value.Should().Be(200m);
    }

    // ---- Boundary ----

    [Fact]
    public void Determine_RawQuantityExceedsRequestedQuantity_CapsToRequested()
    {
        TradeIntent intent = ValidIntent(requestedQuantity: 50m);
        PositionSizingResult result = PositionSizingEngine.Determine(BuildContext(intent: intent));

        result.IsRejected.Should().BeFalse();
        result.ApprovedQuantity!.Value.Value.Should().Be(50m);
        result.LimitingFactors.Should().Contain(f => f.Contains("requested quantity"));
    }

    [Fact]
    public void Determine_ExceedsSafetyCeilingNotional_CapsToCeiling()
    {
        // riskAmount = 10,000,000 * 2% = 200,000; riskPerUnit = 10 -> raw quantity 20,000 -> notional 2,000,000.
        // SafetyCeilings.Default.MaxOrderNotional = 50,000 -> capped quantity = 500.
        PositionSizingResult result = PositionSizingEngine.Determine(
            BuildContext(equityQuoteValue: 10_000_000m, intent: ValidIntent(requestedQuantity: 1_000_000m)));

        result.IsRejected.Should().BeFalse();
        result.ApprovedQuantity!.Value.Value.Should().Be(500m);
        result.LimitingFactors.Should().Contain(f => f.Contains("max order notional"));
    }

    // ---- Failure: missing/invalid method inputs ----

    [Fact]
    public void Determine_NoReferencePrice_Rejects()
    {
        TradeIntent intent = TradeIntent.Create("TestStrategy", BtcUsdt, TradeSide.Buy, Quantity.Create(1m), "No price.", At);
        PositionSizingResult result = PositionSizingEngine.Determine(BuildContext(intent: intent));

        result.IsRejected.Should().BeTrue();
        result.ApprovedQuantity.Should().BeNull();
    }

    [Fact]
    public void Determine_FixedFractional_MissingStopLoss_Rejects()
    {
        TradeIntent intent = TradeIntent.Create(
            "TestStrategy", BtcUsdt, TradeSide.Buy, Quantity.Create(1000m), "No stop.", At, Price.Create(100m));
        PositionSizingResult result = PositionSizingEngine.Determine(BuildContext(intent: intent));

        result.IsRejected.Should().BeTrue();
        result.Explanation.Should().Contain("StopLossPrice");
    }

    [Fact]
    public void Determine_FixedFractional_StopEqualsReference_Rejects()
    {
        TradeIntent intent = ValidIntent(entry: 100m, stop: 100m);
        PositionSizingResult result = PositionSizingEngine.Determine(BuildContext(intent: intent));

        result.IsRejected.Should().BeTrue();
    }

    [Fact]
    public void Determine_Volatility_MissingAtr_Rejects()
    {
        PositionSizingParameters parameters = PositionSizingParameters.Create(PositionSizingMethod.Volatility, volatilityAtrMultiplier: 2m);
        PositionSizingResult result = PositionSizingEngine.Determine(BuildContext(parameters: parameters, atrValue: null));

        result.IsRejected.Should().BeTrue();
        result.Explanation.Should().Contain("ATR");
    }

    [Fact]
    public void Determine_Volatility_NonPositiveAtr_Rejects()
    {
        PositionSizingParameters parameters = PositionSizingParameters.Create(PositionSizingMethod.Volatility, volatilityAtrMultiplier: 2m);
        PositionSizingResult result = PositionSizingEngine.Determine(BuildContext(parameters: parameters, atrValue: 0m));

        result.IsRejected.Should().BeTrue();
    }

    // ---- Exposure limits ----

    [Fact]
    public void Determine_PortfolioExposureLimit_CapsQuantity()
    {
        // Limit 5% of 100,000 = 5,000 headroom; raw notional would be 200*100=20,000 -> capped to 50 units.
        PositionSizingParameters parameters = FixedFractionalParameters(maxPortfolio: Percentage.FromPercent(5m));
        PositionSizingResult result = PositionSizingEngine.Determine(BuildContext(parameters: parameters));

        result.IsRejected.Should().BeFalse();
        result.ApprovedQuantity!.Value.Value.Should().Be(50m);
        result.LimitingFactors.Should().Contain(f => f.Contains("portfolio exposure limit"));
    }

    [Fact]
    public void Determine_PortfolioExposureLimit_AlreadyAtLimit_Rejects()
    {
        PositionSizingParameters parameters = FixedFractionalParameters(maxPortfolio: Percentage.FromPercent(5m));
        List<ExistingExposure> existing = [ExistingExposure.Create(EthUsdt, Usdt, null, 5_000m)];
        PositionSizingResult result = PositionSizingEngine.Determine(BuildContext(parameters: parameters, openPositions: existing));

        result.IsRejected.Should().BeTrue();
        result.Explanation.Should().Contain("headroom");
    }

    [Fact]
    public void Determine_SymbolExposureLimit_CapsQuantity()
    {
        PositionSizingParameters parameters = FixedFractionalParameters(maxSymbol: Percentage.FromPercent(5m));
        PositionSizingResult result = PositionSizingEngine.Determine(BuildContext(parameters: parameters));

        result.IsRejected.Should().BeFalse();
        result.ApprovedQuantity!.Value.Value.Should().Be(50m);
        result.LimitingFactors.Should().Contain(f => f.Contains("symbol exposure limit"));
    }

    [Fact]
    public void Determine_QuoteAssetExposureLimit_CapsQuantity()
    {
        PositionSizingParameters parameters = FixedFractionalParameters(maxQuoteAsset: Percentage.FromPercent(5m));
        PositionSizingResult result = PositionSizingEngine.Determine(BuildContext(parameters: parameters));

        result.IsRejected.Should().BeFalse();
        result.ApprovedQuantity!.Value.Value.Should().Be(50m);
        result.LimitingFactors.Should().Contain(f => f.Contains("quote-asset exposure limit"));
    }

    [Fact]
    public void Determine_QuoteAssetExposureLimit_NoSymbolInfoSupplied_Rejects()
    {
        PositionSizingParameters parameters = FixedFractionalParameters(maxQuoteAsset: Percentage.FromPercent(5m));
        PositionSizingResult result = PositionSizingEngine.Determine(BuildContext(parameters: parameters, includeSymbolInfo: false));

        result.IsRejected.Should().BeTrue();
        result.Explanation.Should().Contain("quote asset");
    }

    [Fact]
    public void Determine_CorrelatedExposureLimit_WithMatchingGroup_CapsQuantity()
    {
        PositionSizingParameters parameters = FixedFractionalParameters(maxCorrelated: Percentage.FromPercent(5m));
        List<ExistingExposure> existing = [ExistingExposure.Create(EthUsdt, Usdt, "L1-majors", 2_500m)];
        PositionSizingResult result = PositionSizingEngine.Determine(
            BuildContext(parameters: parameters, openPositions: existing, correlationGroup: "L1-majors"));

        result.IsRejected.Should().BeFalse();
        // headroom = 5,000 - 2,500 = 2,500 -> 25 units.
        result.ApprovedQuantity!.Value.Value.Should().Be(25m);
        result.LimitingFactors.Should().Contain(f => f.Contains("correlated-exposure limit"));
    }

    [Fact]
    public void Determine_CorrelatedExposureLimit_NoGroupAssignedToThisTrade_IsNotEnforced()
    {
        PositionSizingParameters parameters = FixedFractionalParameters(maxCorrelated: Percentage.FromPercent(1m));
        List<ExistingExposure> existing = [ExistingExposure.Create(EthUsdt, Usdt, "L1-majors", 50_000m)];
        PositionSizingResult result = PositionSizingEngine.Determine(
            BuildContext(parameters: parameters, openPositions: existing, correlationGroup: null));

        result.IsRejected.Should().BeFalse();
        result.ApprovedQuantity!.Value.Value.Should().Be(200m);
    }

    // ---- Concurrent-position limit ----

    [Fact]
    public void Determine_ConcurrentPositionLimitReached_NewSymbol_Rejects()
    {
        TradingPolicy tightPolicy = ValidPolicy(maxOpenPositions: 1);
        List<ExistingExposure> existing = [ExistingExposure.Create(EthUsdt, Usdt, null, 1_000m)];
        PositionSizingResult result = PositionSizingEngine.Determine(BuildContext(policy: tightPolicy, openPositions: existing));

        result.IsRejected.Should().BeTrue();
        result.Explanation.Should().Contain("Concurrent open position count");
    }

    [Fact]
    public void Determine_ConcurrentPositionLimitReached_AddingToExistingSymbol_StillAllowed()
    {
        TradingPolicy tightPolicy = ValidPolicy(maxOpenPositions: 1);
        List<ExistingExposure> existing = [ExistingExposure.Create(BtcUsdt, Usdt, null, 1_000m)];
        PositionSizingResult result = PositionSizingEngine.Determine(BuildContext(policy: tightPolicy, openPositions: existing));

        result.IsRejected.Should().BeFalse();
    }

    // ---- Exchange filter rounding ----

    [Fact]
    public void Determine_LotSizeStepRounding_RoundsDown()
    {
        ExchangeSymbolInfo steppedSymbolInfo = ExchangeSymbolInfo.Create(
            BtcUsdt, SymbolTradingStatus.Trading, Btc, 8, Usdt, 8, true,
            PriceFilter.Create(0.01m, 0m, 0m), LotSizeFilter.Create(1m, 0m, 3m), NotionalFilter.Create(1m, 0m, true, false));
        // Raw quantity 200 with minQty=1, step=3 -> steps=floor((200-1)/3)=66 -> 1 + 198 = 199.
        PositionSizingResult result = PositionSizingEngine.Determine(BuildContext(symbolInfo: steppedSymbolInfo));

        result.IsRejected.Should().BeFalse();
        result.ApprovedQuantity!.Value.Value.Should().Be(199m);
        result.LimitingFactors.Should().Contain(f => f.Contains("lot-size step"));
    }

    [Fact]
    public void Determine_RoundedBelowExchangeMinimum_Rejects()
    {
        PositionSizingParameters parameters = FixedFractionalParameters(maxSymbol: Percentage.FromPercent(0.01m));
        ExchangeSymbolInfo highMinQtySymbolInfo = ExchangeSymbolInfo.Create(
            BtcUsdt, SymbolTradingStatus.Trading, Btc, 8, Usdt, 8, true,
            PriceFilter.Create(0.01m, 0m, 0m), LotSizeFilter.Create(50m, 0m, 1m), NotionalFilter.Create(1m, 0m, true, false));
        PositionSizingResult result = PositionSizingEngine.Determine(
            BuildContext(parameters: parameters, symbolInfo: highMinQtySymbolInfo));

        result.IsRejected.Should().BeTrue();
        result.Explanation.Should().Contain("minimum quantity");
    }

    [Fact]
    public void Determine_FinalNotionalBelowExchangeMinimum_Rejects()
    {
        PositionSizingParameters parameters = FixedFractionalParameters(maxSymbol: Percentage.FromPercent(1m));
        ExchangeSymbolInfo highMinNotionalSymbolInfo = ExchangeSymbolInfo.Create(
            BtcUsdt, SymbolTradingStatus.Trading, Btc, 8, Usdt, 8, true,
            PriceFilter.Create(0.01m, 0m, 0m), LotSizeFilter.Create(0.0001m, 0m, 0m), NotionalFilter.Create(5_000m, 0m, true, false));
        // Symbol headroom = 1% * 100,000 = 1,000 -> quantity 10 -> notional 1,000 < minNotional 5,000.
        PositionSizingResult result = PositionSizingEngine.Determine(
            BuildContext(parameters: parameters, symbolInfo: highMinNotionalSymbolInfo));

        result.IsRejected.Should().BeTrue();
        result.Explanation.Should().Contain("notional filter");
    }

    // ---- Recovery ----

    [Fact]
    public void Determine_AfterARejection_SubsequentValidCallStillSucceeds()
    {
        PositionSizingResult rejected = PositionSizingEngine.Determine(BuildContext(includeSymbolInfo: false, parameters: FixedFractionalParameters(maxQuoteAsset: Percentage.FromPercent(5m))));
        rejected.IsRejected.Should().BeTrue();

        PositionSizingResult approved = PositionSizingEngine.Determine(BuildContext());
        approved.IsRejected.Should().BeFalse();
        approved.ApprovedQuantity!.Value.Value.Should().Be(200m);
    }

    // ---- Concurrency ----

    [Fact]
    public void Determine_ManyIdenticalContextsConcurrently_AllProduceTheSameResult()
    {
        var contexts = Enumerable.Range(0, 50).Select(_ => BuildContext()).ToList();
        var results = new PositionSizingResult[contexts.Count];

        Parallel.For(0, contexts.Count, i => results[i] = PositionSizingEngine.Determine(contexts[i]));

        results.Should().OnlyContain(r => !r.IsRejected && r.ApprovedQuantity!.Value.Value == 200m);
    }
}
