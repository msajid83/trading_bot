using TradingBot.Domain.Futures;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;

namespace TradingBot.Domain.Tests.Futures;

public sealed class FuturesCircuitBreakerEngineTests
{
    private static readonly Instant Now = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static FuturesAccountSnapshot HealthyAccount() =>
        FuturesAccountSnapshot.Create(true, 10_000m, 10_000m, 0m, 100m, 9_900m, [], Now);

    // ---- Normal ----

    [Fact]
    public void Evaluate_HealthyAccount_NoBreakerFires()
    {
        var context = new FuturesCircuitBreakerContext(HealthyAccount(), Now, FuturesCircuitBreakerParameters.Default);

        FuturesCircuitBreakerEvaluation evaluation = FuturesCircuitBreakerEngine.Evaluate(context);

        evaluation.SystemHaltRequired.Should().BeFalse();
        evaluation.Outcomes.Should().OnlyContain(o => !o.Triggered);
    }

    [Fact]
    public void Evaluate_MaintenanceMarginRatioBreach_FiresAndHalts()
    {
        FuturesAccountSnapshot dangerousAccount = FuturesAccountSnapshot.Create(true, 10_000m, 1_000m, -9_000m, 600m, 0m, [], Now);
        var safetyMachine = SafetyStateMachine.CreateNormal(Now);
        var context = new FuturesCircuitBreakerContext(dangerousAccount, Now, FuturesCircuitBreakerParameters.Default, safetyMachine);

        FuturesCircuitBreakerEvaluation evaluation = FuturesCircuitBreakerEngine.Evaluate(context);

        evaluation.SystemHaltRequired.Should().BeTrue();
        safetyMachine.State.Should().Be(SafetyState.Halted);
    }

    [Fact]
    public void Evaluate_UnrealizedLossRatioBreach_Fires()
    {
        FuturesAccountSnapshot lossyAccount = FuturesAccountSnapshot.Create(true, 10_000m, 7_000m, -3_000m, 50m, 6_950m, [], Now);
        var context = new FuturesCircuitBreakerContext(lossyAccount, Now, FuturesCircuitBreakerParameters.Default);

        FuturesCircuitBreakerEvaluation evaluation = FuturesCircuitBreakerEngine.Evaluate(context);

        evaluation.SystemHaltRequired.Should().BeTrue();
        evaluation.Outcomes.Single(o => o.Kind == FuturesCircuitBreakerKind.UnrealizedLossRatio).Triggered.Should().BeTrue();
    }

    // ---- Boundary ----

    [Fact]
    public void Evaluate_NoParametersConfigured_NeverFires()
    {
        FuturesCircuitBreakerParameters unconfigured = FuturesCircuitBreakerParameters.Create(null, null);
        FuturesAccountSnapshot dangerousAccount = FuturesAccountSnapshot.Create(true, 10_000m, 1_000m, -9_000m, 900m, 0m, [], Now);
        var context = new FuturesCircuitBreakerContext(dangerousAccount, Now, unconfigured);

        FuturesCircuitBreakerEvaluation evaluation = FuturesCircuitBreakerEngine.Evaluate(context);

        evaluation.SystemHaltRequired.Should().BeFalse();
    }

    [Fact]
    public void Evaluate_PositiveUnrealizedProfit_UnrealizedLossCheckNeverFires()
    {
        FuturesAccountSnapshot profitableAccount = FuturesAccountSnapshot.Create(true, 10_000m, 12_000m, 2_000m, 50m, 11_950m, [], Now);
        var context = new FuturesCircuitBreakerContext(profitableAccount, Now, FuturesCircuitBreakerParameters.Default);

        FuturesCircuitBreakerEvaluation evaluation = FuturesCircuitBreakerEngine.Evaluate(context);

        evaluation.Outcomes.Single(o => o.Kind == FuturesCircuitBreakerKind.UnrealizedLossRatio).Triggered.Should().BeFalse();
    }

    [Fact]
    public void Evaluate_AlreadyEmergencyStopped_DoesNotOverrideExistingState()
    {
        FuturesAccountSnapshot dangerousAccount = FuturesAccountSnapshot.Create(true, 10_000m, 1_000m, -9_000m, 600m, 0m, [], Now);
        var safetyMachine = SafetyStateMachine.CreateNormal(Now);
        safetyMachine.EmergencyStop(Now, "Manual emergency stop.");
        var context = new FuturesCircuitBreakerContext(dangerousAccount, Now, FuturesCircuitBreakerParameters.Default, safetyMachine);

        FuturesCircuitBreakerEngine.Evaluate(context);

        safetyMachine.State.Should().Be(SafetyState.EmergencyStopped, "an emergency stop must never be clobbered by a lesser trigger");
    }

    // ---- Failure ----

    [Fact]
    public void Evaluate_NullContext_Throws()
    {
        Action act = () => FuturesCircuitBreakerEngine.Evaluate(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- Recovery ----

    [Fact]
    public void Evaluate_NoSafetyMachineSupplied_StillReportsOutcomesWithoutThrowing()
    {
        FuturesAccountSnapshot dangerousAccount = FuturesAccountSnapshot.Create(true, 10_000m, 1_000m, -9_000m, 600m, 0m, [], Now);
        var context = new FuturesCircuitBreakerContext(dangerousAccount, Now, FuturesCircuitBreakerParameters.Default, SafetyMachine: null);

        FuturesCircuitBreakerEvaluation evaluation = FuturesCircuitBreakerEngine.Evaluate(context);

        evaluation.SystemHaltRequired.Should().BeTrue();
    }
}
