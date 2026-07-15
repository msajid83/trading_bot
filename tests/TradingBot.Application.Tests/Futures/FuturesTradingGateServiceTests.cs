using TradingBot.Application.Futures;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Futures;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.Futures;

public sealed class FuturesTradingGateServiceTests
{
    private static readonly Instant Now = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    private static FuturesAccountSnapshot EmptySnapshot() =>
        FuturesAccountSnapshot.Create(true, 10_000m, 10_000m, 0m, 0m, 10_000m, [], Now);

    // ---- Normal ----

    [Fact]
    public async Task EvaluateAsync_FuturesTradingProhibitedBySafetyCeilings_Denies()
    {
        var client = new FakeFuturesAccountClient { SnapshotToReturn = EmptySnapshot(), PositionModeToReturn = PositionMode.OneWay };
        var sut = new FuturesTradingGateService(client, SafetyCeilings.Default);

        FuturesTradingGateResult result = await sut.EvaluateAsync(CancellationToken.None);

        result.Allowed.Should().BeFalse("SafetyCeilings.Default.FuturesTradingPermitted is hard-coded false");
        result.Reasons.Should().ContainSingle(r => r.Contains("not permitted"));
    }

    [Fact]
    public async Task EvaluateAsync_HedgeModeReportedByAccount_IncludesPositionModeReason()
    {
        var client = new FakeFuturesAccountClient { SnapshotToReturn = EmptySnapshot(), PositionModeToReturn = PositionMode.Hedge };
        var sut = new FuturesTradingGateService(client, SafetyCeilings.Default);

        FuturesTradingGateResult result = await sut.EvaluateAsync(CancellationToken.None);

        result.Reasons.Should().Contain(r => r.Contains("Position mode"));
    }

    [Fact]
    public async Task EvaluateAsync_CrossMarginOpenPositionReportedByAccount_IncludesMarginReason()
    {
        FuturesPosition crossPosition = FuturesPosition.Create(BtcUsdt, null, MarginType.Cross, 10, 50_000m, 0.1m, 0m, 0m, Now);
        FuturesAccountSnapshot snapshot = FuturesAccountSnapshot.Create(true, 10_000m, 10_000m, 0m, 0m, 10_000m, [crossPosition], Now);
        var client = new FakeFuturesAccountClient { SnapshotToReturn = snapshot, PositionModeToReturn = PositionMode.OneWay };
        var sut = new FuturesTradingGateService(client, SafetyCeilings.Default);

        FuturesTradingGateResult result = await sut.EvaluateAsync(CancellationToken.None);

        result.Reasons.Should().Contain(r => r.Contains("Cross"));
    }

    // ---- Failure ----

    [Fact]
    public async Task EvaluateAsync_AccountClientThrows_Propagates()
    {
        var client = new FakeFuturesAccountClient(); // no snapshot configured
        var sut = new FuturesTradingGateService(client, SafetyCeilings.Default);

        Func<Task> act = () => sut.EvaluateAsync(CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}
