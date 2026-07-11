using TradingBot.Domain.Configuration;

namespace TradingBot.Domain.Tests.Configuration;

public sealed class SafetyCeilingsTests
{
    [Fact]
    public void Default_HasFuturesTradingPermittedFalse()
    {
        // Non-negotiable: futures remain disabled until separately approved.
        SafetyCeilings.Default.FuturesTradingPermitted.Should().BeFalse();
    }

    [Fact]
    public void Default_IsTheSameInstanceEveryTime()
    {
        SafetyCeilings.Default.Should().BeSameAs(SafetyCeilings.Default);
    }

    [Fact]
    public void Default_HasPositiveNumericLimits()
    {
        SafetyCeilings ceilings = SafetyCeilings.Default;

        ceilings.MaxRiskPerTradePercent.Value.Should().BeGreaterThan(0m);
        ceilings.MaxDailyLossPercent.Value.Should().BeGreaterThan(0m);
        ceilings.MaxOpenPositions.Should().BeGreaterThan(0);
        ceilings.MaxOrderNotional.Should().BeGreaterThan(0m);
    }
}
