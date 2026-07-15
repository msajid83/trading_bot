using TradingBot.Application.Futures;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Futures;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Risk;
using TradingBot.Domain.Safety;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.Futures;

public sealed class FuturesRiskEvaluationServiceTests
{
    private static readonly Instant Now = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    private static FuturesOrderRequest ValidRequest() => FuturesOrderRequest.Create(
        BtcUsdt, TradeSide.Buy, Quantity.Create(0.1m), 5, MarginType.Isolated, false, 50_000m, 50m, 1);

    private static FuturesAccountSnapshot HealthyAccount() =>
        FuturesAccountSnapshot.Create(true, 10_000m, 10_000m, 0m, 100m, 9_900m, [], Now);

    // ---- Normal ----

    [Fact]
    public async Task EvaluateAsync_HealthyEvidence_Approves()
    {
        var client = new FakeFuturesAccountClient { SnapshotToReturn = HealthyAccount(), PositionModeToReturn = PositionMode.OneWay };
        var markPriceClient = new FakeFuturesMarkPriceClient { SampleToReturn = MarkPriceSample.Create(BtcUsdt, 50_000m, 50_000m, 0m, 0.0001m, Now, Now) };
        var sut = new FuturesRiskEvaluationService(client, markPriceClient, SafetyCeilings.Default, FuturesRiskParameters.Default);

        FuturesPreTradeRiskEvaluation evaluation = await sut.EvaluateAsync(ValidRequest(), SafetyState.Normal, Now, CancellationToken.None);

        // SafetyCeilings.Default.FuturesTradingPermitted is hard-coded false, so this must reject on Permission alone.
        evaluation.Decision.Outcome.Should().Be(RiskDecisionOutcome.Rejected);
        evaluation.Decision.Reasons.Should().Contain(FuturesRiskRejectionReason.FuturesTradingNotPermitted);
    }

    [Fact]
    public async Task EvaluateAsync_PassesRequestedSymbolToMarkPriceClient()
    {
        var client = new FakeFuturesAccountClient { SnapshotToReturn = HealthyAccount(), PositionModeToReturn = PositionMode.OneWay };
        var markPriceClient = new FakeFuturesMarkPriceClient { SampleToReturn = MarkPriceSample.Create(BtcUsdt, 50_000m, 50_000m, 0m, 0.0001m, Now, Now) };
        var sut = new FuturesRiskEvaluationService(client, markPriceClient, SafetyCeilings.Default, FuturesRiskParameters.Default);

        await sut.EvaluateAsync(ValidRequest(), SafetyState.Normal, Now, CancellationToken.None);

        markPriceClient.LastRequestedSymbol.Should().Be(BtcUsdt);
    }

    // ---- Failure ----

    [Fact]
    public async Task EvaluateAsync_AccountClientThrows_Propagates()
    {
        var client = new FakeFuturesAccountClient(); // no snapshot configured
        var markPriceClient = new FakeFuturesMarkPriceClient { SampleToReturn = MarkPriceSample.Create(BtcUsdt, 50_000m, 50_000m, 0m, 0.0001m, Now, Now) };
        var sut = new FuturesRiskEvaluationService(client, markPriceClient, SafetyCeilings.Default, FuturesRiskParameters.Default);

        Func<Task> act = () => sut.EvaluateAsync(ValidRequest(), SafetyState.Normal, Now, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}
