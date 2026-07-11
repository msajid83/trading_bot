using TradingBot.Domain.Configuration;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Configuration;

public sealed class TradingPolicyTests
{
    private static readonly SafetyCeilings Ceilings = SafetyCeilings.Default;

    private static TradingPolicy CreateValid(
        OperatingMode mode = OperatingMode.Simulation,
        bool liveTradingEnabled = false,
        bool futuresEnabled = false,
        decimal? riskPercent = null,
        decimal? dailyLossPercent = null,
        int maxOpenPositions = 1,
        decimal maxOrderNotional = 1_000m) =>
        TradingPolicy.Create(
            Ceilings,
            mode,
            liveTradingEnabled,
            futuresEnabled,
            Percentage.Create(riskPercent ?? 0.01m),
            Percentage.Create(dailyLossPercent ?? 0.02m),
            maxOpenPositions,
            maxOrderNotional,
            []);

    [Fact]
    public void Create_WithinCeilings_Succeeds()
    {
        TradingPolicy policy = CreateValid();

        policy.OperatingMode.Should().Be(OperatingMode.Simulation);
    }

    [Fact]
    public void Create_RiskPercentAtCeiling_Succeeds()
    {
        TradingPolicy policy = CreateValid(riskPercent: Ceilings.MaxRiskPerTradePercent.Value);

        policy.RiskPerTradePercent.Should().Be(Ceilings.MaxRiskPerTradePercent);
    }

    [Fact]
    public void Create_RiskPercentAboveCeiling_ThrowsWithViolationDetail()
    {
        decimal aboveCeiling = Ceilings.MaxRiskPerTradePercent.Value + 0.001m;

        Action act = () => CreateValid(riskPercent: aboveCeiling);

        act.Should().Throw<PolicyValidationException>()
            .Which.Violations.Should().Contain(v => v.Contains("RiskPerTradePercent", StringComparison.Ordinal));
    }

    [Fact]
    public void Create_DailyLossAboveCeiling_Throws()
    {
        decimal aboveCeiling = Ceilings.MaxDailyLossPercent.Value + 0.001m;

        Action act = () => CreateValid(dailyLossPercent: aboveCeiling);

        act.Should().Throw<PolicyValidationException>();
    }

    [Fact]
    public void Create_MaxOpenPositionsAboveCeiling_Throws()
    {
        Action act = () => CreateValid(maxOpenPositions: Ceilings.MaxOpenPositions + 1);

        act.Should().Throw<PolicyValidationException>();
    }

    [Fact]
    public void Create_MaxOpenPositionsZero_Throws()
    {
        Action act = () => CreateValid(maxOpenPositions: 0);

        act.Should().Throw<PolicyValidationException>();
    }

    [Fact]
    public void Create_MaxOrderNotionalAboveCeiling_Throws()
    {
        Action act = () => CreateValid(maxOrderNotional: Ceilings.MaxOrderNotional + 1m);

        act.Should().Throw<PolicyValidationException>();
    }

    [Fact]
    public void Create_FuturesEnabledTrue_AlwaysThrows()
    {
        // Non-negotiable: futures remain disabled until separately approved. This must fail
        // even if every other field is otherwise valid.
        Action act = () => CreateValid(futuresEnabled: true);

        act.Should().Throw<PolicyValidationException>()
            .Which.Violations.Should().Contain(v => v.Contains("FuturesEnabled", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(OperatingMode.Simulation)]
    [InlineData(OperatingMode.Backtest)]
    [InlineData(OperatingMode.WalkForward)]
    [InlineData(OperatingMode.Paper)]
    [InlineData(OperatingMode.Testnet)]
    [InlineData(OperatingMode.LiveShadow)]
    public void Create_LiveTradingEnabledOutsideRealOrderMode_Throws(OperatingMode mode)
    {
        Action act = () => CreateValid(mode: mode, liveTradingEnabled: true);

        act.Should().Throw<PolicyValidationException>()
            .Which.Violations.Should().Contain(v => v.Contains("LiveTradingEnabled", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(OperatingMode.LiveManual)]
    [InlineData(OperatingMode.LiveAutonomous)]
    public void Create_LiveTradingEnabledInRealOrderMode_Succeeds(OperatingMode mode)
    {
        TradingPolicy policy = CreateValid(mode: mode, liveTradingEnabled: true);

        policy.LiveTradingEnabled.Should().BeTrue();
    }

    [Fact]
    public void Create_CollectsMultipleViolationsAtOnce()
    {
        Action act = () => TradingPolicy.Create(
            Ceilings,
            OperatingMode.Simulation,
            liveTradingEnabled: true, // violates: not a real-order mode
            futuresEnabled: true, // violates: futures never permitted
            Percentage.Create(0.01m),
            Percentage.Create(0.02m),
            maxOpenPositions: 0, // violates: must be positive
            maxOrderNotional: 100m,
            allowedSymbols: []);

        act.Should().Throw<PolicyValidationException>()
            .Which.Violations.Should().HaveCountGreaterThanOrEqualTo(3);
    }

    [Fact]
    public void Create_DeduplicatesAllowedSymbols()
    {
        TradingPolicy policy = TradingPolicy.Create(
            Ceilings,
            OperatingMode.Simulation,
            liveTradingEnabled: false,
            futuresEnabled: false,
            Percentage.Create(0.01m),
            Percentage.Create(0.02m),
            maxOpenPositions: 1,
            maxOrderNotional: 100m,
            allowedSymbols: [Symbol.Create("BTCUSDT"), Symbol.Create("btcusdt")]);

        policy.AllowedSymbols.Should().ContainSingle();
    }

    [Fact]
    public void ConservativeDefault_IsValidAndSafe()
    {
        TradingPolicy policy = TradingPolicy.ConservativeDefault(Ceilings);

        policy.LiveTradingEnabled.Should().BeFalse();
        policy.FuturesEnabled.Should().BeFalse();
        policy.AllowedSymbols.Should().BeEmpty();
    }
}
