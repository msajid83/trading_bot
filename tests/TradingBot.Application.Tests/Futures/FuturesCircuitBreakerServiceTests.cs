using TradingBot.Application.Futures;
using TradingBot.Domain.Futures;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;

namespace TradingBot.Application.Tests.Futures;

public sealed class FuturesCircuitBreakerServiceTests
{
    private static readonly Instant Now = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static FuturesAccountSnapshot HealthyAccount() =>
        FuturesAccountSnapshot.Create(true, 10_000m, 10_000m, 0m, 100m, 9_900m, [], Now);

    private static FuturesAccountSnapshot DangerousAccount() =>
        FuturesAccountSnapshot.Create(true, 10_000m, 1_000m, -9_000m, 600m, 0m, [], Now);

    // ---- Normal ----

    [Fact]
    public async Task EvaluateAsync_HealthyAccount_NoBreakerFires()
    {
        var client = new FakeFuturesAccountClient { SnapshotToReturn = HealthyAccount() };
        var sut = new FuturesCircuitBreakerService(client, FuturesCircuitBreakerParameters.Default);

        FuturesCircuitBreakerEvaluation evaluation = await sut.EvaluateAsync(Now, safetyMachine: null, CancellationToken.None);

        evaluation.SystemHaltRequired.Should().BeFalse();
    }

    [Fact]
    public async Task EvaluateAsync_DangerousAccountWithSafetyMachine_HaltsMachine()
    {
        var client = new FakeFuturesAccountClient { SnapshotToReturn = DangerousAccount() };
        var sut = new FuturesCircuitBreakerService(client, FuturesCircuitBreakerParameters.Default);
        var safetyMachine = SafetyStateMachine.CreateNormal(Now);

        FuturesCircuitBreakerEvaluation evaluation = await sut.EvaluateAsync(Now, safetyMachine, CancellationToken.None);

        evaluation.SystemHaltRequired.Should().BeTrue();
        safetyMachine.State.Should().Be(SafetyState.Halted);
    }

    // ---- Failure ----

    [Fact]
    public async Task EvaluateAsync_AccountClientThrows_Propagates()
    {
        var client = new FakeFuturesAccountClient(); // no snapshot configured
        var sut = new FuturesCircuitBreakerService(client, FuturesCircuitBreakerParameters.Default);

        Func<Task> act = () => sut.EvaluateAsync(Now, null, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}
