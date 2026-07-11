using TradingBot.Application.Configuration;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.Configuration;

public sealed class PolicyEngineTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static PolicyEngine CreateEngine(OperatingMode mode = OperatingMode.Simulation) =>
        new(SafetyCeilings.Default, mode, Now());

    [Fact]
    public void Constructor_SeedsHistoryWithVersionOne()
    {
        PolicyEngine engine = CreateEngine();

        engine.History.Should().ContainSingle();
        engine.History[0].Version.Should().Be(ConfigurationVersion.Initial);
    }

    [Fact]
    public void Current_InSimulationMode_DefersToModeProfileAtCeiling()
    {
        PolicyEngine engine = CreateEngine(OperatingMode.Simulation);

        EffectivePolicy effective = engine.Current;

        effective.RiskPerTradePercent.Source.Should().Be(EffectiveSettingSource.ModeProfile);
        effective.RiskPerTradePercent.Value.Should().Be(SafetyCeilings.Default.MaxRiskPerTradePercent.Value);
    }

    [Fact]
    public void ApplyUserOverride_TighterThanModeProfile_SourceIsUserOverride()
    {
        PolicyEngine engine = CreateEngine(OperatingMode.Simulation);
        var userOverride = new PolicyOverride { RiskPerTradePercent = Percentage.FromPercent(0.5m) };

        EffectivePolicy effective = engine.ApplyUserOverride(userOverride, "owner:jdoe", "Tighten risk.", Now());

        effective.RiskPerTradePercent.Source.Should().Be(EffectiveSettingSource.UserOverride);
        effective.RiskPerTradePercent.Value.Should().Be(0.005m);
        effective.Version.Should().Be(ConfigurationVersion.Initial.Next());
    }

    [Fact]
    public void ApplyUserOverride_ExceedingCeiling_IsClampedNotThrown()
    {
        // The engine must never throw for a well-formed but too-generous override; it clamps
        // and reports the clamp via EffectiveSettingSource so the operator can see it happened.
        PolicyEngine engine = CreateEngine(OperatingMode.Simulation);
        SafetyCeilings ceilings = SafetyCeilings.Default;
        var userOverride = new PolicyOverride
        {
            RiskPerTradePercent = Percentage.Create(1m),
            MaxOpenPositions = ceilings.MaxOpenPositions + 1000,
            MaxOrderNotional = ceilings.MaxOrderNotional + 1_000_000m,
        };

        EffectivePolicy effective = engine.ApplyUserOverride(userOverride, "owner:jdoe", "Try to exceed ceiling.", Now());

        effective.RiskPerTradePercent.Source.Should().Be(EffectiveSettingSource.ClampedForSafety);
        effective.RiskPerTradePercent.Value.Should().Be(ceilings.MaxRiskPerTradePercent.Value);
        effective.MaxOpenPositions.Source.Should().Be(EffectiveSettingSource.ClampedForSafety);
        effective.MaxOpenPositions.Value.Should().Be(ceilings.MaxOpenPositions);
        effective.MaxOrderNotional.Source.Should().Be(EffectiveSettingSource.ClampedForSafety);
        effective.MaxOrderNotional.Value.Should().Be(ceilings.MaxOrderNotional);
    }

    [Fact]
    public void ApplyUserOverride_LiveTradingTrueOutsideLiveMode_IsClampedToFalse()
    {
        PolicyEngine engine = CreateEngine(OperatingMode.Simulation);
        var userOverride = new PolicyOverride { LiveTradingEnabled = true };

        EffectivePolicy effective = engine.ApplyUserOverride(userOverride, "owner:jdoe", "Attempt to go live in sim.", Now());

        effective.LiveTradingEnabled.Value.Should().BeFalse();
        effective.LiveTradingEnabled.Source.Should().Be(EffectiveSettingSource.ClampedForSafety);
    }

    [Fact]
    public void ApplyUserOverride_LiveTradingTrueInLiveManualMode_Succeeds()
    {
        PolicyEngine engine = CreateEngine(OperatingMode.LiveManual);
        var userOverride = new PolicyOverride { LiveTradingEnabled = true };

        EffectivePolicy effective = engine.ApplyUserOverride(userOverride, "owner:jdoe", "Go live, micro size.", Now());

        effective.LiveTradingEnabled.Value.Should().BeTrue();
        effective.LiveTradingEnabled.Source.Should().Be(EffectiveSettingSource.UserOverride);
    }

    [Fact]
    public void ApplyUserOverride_FuturesEnabledTrue_IsClampedToFalse()
    {
        // Non-negotiable: futures remain disabled until separately approved, even under a
        // deliberate user override.
        PolicyEngine engine = CreateEngine(OperatingMode.LiveAutonomous);
        var userOverride = new PolicyOverride { FuturesEnabled = true };

        EffectivePolicy effective = engine.ApplyUserOverride(userOverride, "owner:jdoe", "Attempt futures.", Now());

        effective.FuturesEnabled.Value.Should().BeFalse();
        effective.FuturesEnabled.Source.Should().Be(EffectiveSettingSource.ClampedForSafety);
    }

    [Fact]
    public void ChangeOperatingMode_ReResolvesAgainstSameUserOverride()
    {
        PolicyEngine engine = CreateEngine(OperatingMode.Simulation);
        engine.ApplyUserOverride(new PolicyOverride { MaxOpenPositions = 2 }, "owner:jdoe", "Set 2 positions.", Now());

        EffectivePolicy afterModeChange = engine.ChangeOperatingMode(OperatingMode.Testnet, "owner:jdoe", "Move to Testnet.", Now());

        afterModeChange.Policy.OperatingMode.Should().Be(OperatingMode.Testnet);
        afterModeChange.MaxOpenPositions.Value.Should().Be(2);
        afterModeChange.MaxOpenPositions.Source.Should().Be(EffectiveSettingSource.UserOverride);
    }

    [Fact]
    public void Rollback_ToEarlierVersion_RestoresItsPolicyAsANewVersion()
    {
        PolicyEngine engine = CreateEngine(OperatingMode.Simulation);
        ConfigurationVersion v1 = ConfigurationVersion.Initial;
        engine.ApplyUserOverride(new PolicyOverride { MaxOpenPositions = 2 }, "owner:jdoe", "Change to 2.", Now());
        engine.ApplyUserOverride(new PolicyOverride { MaxOpenPositions = 3 }, "owner:jdoe", "Change to 3.", Now());

        EffectivePolicy rolledBack = engine.Rollback(v1, "owner:jdoe", "Undo, prefer v1.", Now());

        rolledBack.Version.Should().Be(ConfigurationVersion.FromValue(4));
        rolledBack.Policy.MaxOpenPositions.Should().Be(engine.History.First(r => r.Version == v1).Policy.MaxOpenPositions);
        engine.History.Should().HaveCount(4);
        engine.History[3].RolledBackFromVersion.Should().Be(v1);
    }

    [Fact]
    public void Rollback_ToNonExistentVersion_Throws()
    {
        PolicyEngine engine = CreateEngine();

        Action act = () => engine.Rollback(ConfigurationVersion.FromValue(999), "owner:jdoe", "bad version", Now());

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void History_IsAppendOnly_NeverShrinksAcrossOperations()
    {
        PolicyEngine engine = CreateEngine();
        int before = engine.History.Count;

        engine.ApplyUserOverride(PolicyOverride.Empty, "owner:jdoe", "no-op change", Now());
        engine.ChangeOperatingMode(OperatingMode.Testnet, "owner:jdoe", "move", Now());

        engine.History.Count.Should().Be(before + 2);
    }

    [Fact]
    public void ConcurrentApplyUserOverride_EveryChangeGetsAUniqueSequentialVersion()
    {
        // No lost updates under concurrent configuration changes — a race here would either
        // corrupt history or hand out duplicate version numbers.
        PolicyEngine engine = CreateEngine();
        const int operations = 100;

        Parallel.For(0, operations, i =>
            engine.ApplyUserOverride(
                new PolicyOverride { MaxOpenPositions = 1 + (i % 5) },
                "owner:concurrent",
                $"Change {i}.",
                Now()));

        engine.History.Should().HaveCount(operations + 1);
        List<int> versions = engine.History.Select(r => r.Version.Value).ToList();
        versions.Should().OnlyHaveUniqueItems();
        versions.Should().BeInAscendingOrder();
    }
}
