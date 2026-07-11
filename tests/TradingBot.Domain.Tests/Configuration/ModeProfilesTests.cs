using TradingBot.Domain.Configuration;

namespace TradingBot.Domain.Tests.Configuration;

public sealed class ModeProfilesTests
{
    private static readonly SafetyCeilings Ceilings = SafetyCeilings.Default;

    [Theory]
    [InlineData(OperatingMode.Simulation)]
    [InlineData(OperatingMode.Backtest)]
    [InlineData(OperatingMode.WalkForward)]
    [InlineData(OperatingMode.Paper)]
    [InlineData(OperatingMode.Testnet)]
    [InlineData(OperatingMode.LiveShadow)]
    [InlineData(OperatingMode.LiveManual)]
    [InlineData(OperatingMode.LiveAutonomous)]
    public void For_NeverSetsLiveTradingEnabled(OperatingMode mode)
    {
        // Entering a live-capable mode must never, by itself, turn on live trading.
        PolicyOverride profile = ModeProfiles.For(mode, Ceilings);

        profile.LiveTradingEnabled.Should().BeNull();
    }

    [Theory]
    [InlineData(OperatingMode.Simulation)]
    [InlineData(OperatingMode.Paper)]
    [InlineData(OperatingMode.Testnet)]
    [InlineData(OperatingMode.LiveShadow)]
    public void For_NoCapitalAtRiskModes_AllowUpToCeiling(OperatingMode mode)
    {
        PolicyOverride profile = ModeProfiles.For(mode, Ceilings);

        profile.RiskPerTradePercent.Should().Be(Ceilings.MaxRiskPerTradePercent);
        profile.MaxOpenPositions.Should().Be(Ceilings.MaxOpenPositions);
    }

    [Theory]
    [InlineData(OperatingMode.Backtest)]
    [InlineData(OperatingMode.WalkForward)]
    public void For_OfflineAnalysisModes_ReturnsEmptyOverride(OperatingMode mode)
    {
        PolicyOverride profile = ModeProfiles.For(mode, Ceilings);

        profile.Should().Be(PolicyOverride.Empty);
    }

    [Fact]
    public void For_LiveManual_StaysWellBelowCeiling()
    {
        PolicyOverride profile = ModeProfiles.For(OperatingMode.LiveManual, Ceilings);

        profile.RiskPerTradePercent!.Value.Value.Should().BeLessThan(Ceilings.MaxRiskPerTradePercent.Value);
        profile.MaxOpenPositions.Should().Be(1);
    }

    [Fact]
    public void For_LiveAutonomous_StaysBelowCeilingButAboveManual()
    {
        PolicyOverride manual = ModeProfiles.For(OperatingMode.LiveManual, Ceilings);
        PolicyOverride autonomous = ModeProfiles.For(OperatingMode.LiveAutonomous, Ceilings);

        autonomous.RiskPerTradePercent!.Value.Value.Should().BeGreaterThan(manual.RiskPerTradePercent!.Value.Value);
        autonomous.RiskPerTradePercent!.Value.Value.Should().BeLessThan(Ceilings.MaxRiskPerTradePercent.Value);
    }
}
