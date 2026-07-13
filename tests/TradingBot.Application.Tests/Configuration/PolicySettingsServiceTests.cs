using TradingBot.Application.Configuration;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Tests.Configuration;

/// <summary>Coverage for <see cref="PolicySettingsService"/>.</summary>
public sealed class PolicySettingsServiceTests
{
    private static Instant At(int minute) => Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(minute));

    private static PolicySettingsService BuildSut(out PolicyEngine engine)
    {
        engine = new PolicyEngine(SafetyCeilings.Default, OperatingMode.Simulation, At(0));
        return new PolicySettingsService(engine);
    }

    // ---- Normal ----

    [Fact]
    public void GetCurrent_FreshEngine_ReflectsConservativeBaseDefaults()
    {
        PolicySettingsService sut = BuildSut(out _);

        EffectivePolicy current = sut.GetCurrent();

        current.Policy.OperatingMode.Should().Be(OperatingMode.Simulation);
        current.LiveTradingEnabled.Value.Should().BeFalse();
    }

    [Fact]
    public void ApplyOverride_ValidValues_SucceedsAndAppearsInHistory()
    {
        PolicySettingsService sut = BuildSut(out _);
        var request = new PolicyOverrideRequest(null, null, 1.5m, null, 2, 5000m, ["BTCUSDT", "ETHUSDT"]);

        PolicyChangeResult result = sut.ApplyOverride(request, "test:operator", "widen risk", At(1));

        result.Succeeded.Should().BeTrue();
        result.Policy!.RiskPerTradePercent.Value.Should().Be(0.015m, "1.5% expressed as a fraction, within the 2% ceiling");
        result.Policy.RiskPerTradePercent.Source.Should().Be(EffectiveSettingSource.UserOverride);
        result.Policy.Policy.AllowedSymbols.Should().HaveCount(2);
        sut.GetHistory().Should().HaveCount(2, "the initial startup record plus this override");
    }

    // ---- Boundary: an override that violates a safety ceiling is clamped, not rejected ----

    [Fact]
    public void ApplyOverride_RiskAboveCeiling_ClampsRatherThanFails()
    {
        PolicySettingsService sut = BuildSut(out _);
        var request = new PolicyOverrideRequest(null, null, 100m, null, null, null, null);

        PolicyChangeResult result = sut.ApplyOverride(request, "test:operator", "try to exceed ceiling", At(1));

        result.Succeeded.Should().BeTrue();
        result.Policy!.RiskPerTradePercent.Source.Should().Be(EffectiveSettingSource.ClampedForSafety);
        result.Policy.RiskPerTradePercent.Value.Should().Be(SafetyCeilings.Default.MaxRiskPerTradePercent.Value);
    }

    // ---- Failure: malformed symbol ----

    [Fact]
    public void ApplyOverride_MalformedSymbol_FailsWithoutMutatingState()
    {
        PolicySettingsService sut = BuildSut(out _);
        var request = new PolicyOverrideRequest(null, null, null, null, null, null, ["not a symbol!"]);

        PolicyChangeResult result = sut.ApplyOverride(request, "test:operator", "bad input", At(1));

        result.Succeeded.Should().BeFalse();
        result.ErrorMessage.Should().NotBeNullOrWhiteSpace();
        sut.GetHistory().Should().HaveCount(1, "the failed attempt must not append a new version");
    }

    // ---- Failure: rollback to a version that never existed ----

    [Fact]
    public void Rollback_NonexistentVersion_FailsWithReason()
    {
        PolicySettingsService sut = BuildSut(out _);

        PolicyChangeResult result = sut.Rollback(999, "test:operator", "rollback attempt", At(1));

        result.Succeeded.Should().BeFalse();
        result.ErrorMessage.Should().Contain("999");
    }

    // ---- Recovery: rollback restores a previous value ----

    [Fact]
    public void Rollback_ToEarlierVersion_RestoresItsValues()
    {
        PolicySettingsService sut = BuildSut(out _);
        sut.ApplyOverride(new PolicyOverrideRequest(null, null, 1.5m, null, null, null, null), "test:operator", "first override", At(1));
        sut.ApplyOverride(new PolicyOverrideRequest(null, null, 1.8m, null, null, null, null), "test:operator", "second override", At(2));

        PolicyChangeResult rollback = sut.Rollback(2, "test:operator", "undo the second change", At(3));

        rollback.Succeeded.Should().BeTrue();
        rollback.Policy!.RiskPerTradePercent.Value.Should().Be(0.015m);
        sut.GetHistory().Should().HaveCount(4, "startup + 2 overrides + 1 rollback, history is append-only");
    }

    // ---- Concurrency: PolicyEngine's own lock serializes concurrent overrides ----

    [Fact]
    public void ApplyOverride_ManyParallelCalls_AllSucceedWithoutCorruption()
    {
        PolicySettingsService sut = BuildSut(out _);

        var results = new PolicyChangeResult[20];
        Parallel.For(0, 20, i => results[i] = sut.ApplyOverride(
            new PolicyOverrideRequest(null, null, 1m, null, null, null, null), $"test:operator{i}", "concurrent", At(1)));

        results.Should().OnlyContain(r => r.Succeeded);
        sut.GetHistory().Should().HaveCount(21, "the initial record plus all 20 concurrent overrides, none lost");
    }
}
