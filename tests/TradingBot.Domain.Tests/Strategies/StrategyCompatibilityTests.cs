using TradingBot.Domain.Strategies;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Strategies;

public sealed class StrategyCompatibilityTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Symbol EthUsdt = Symbol.Create("ETHUSDT");

    [Fact]
    public void Create_MaxLessThanMin_Throws()
    {
        Action act = () => StrategyCompatibility.Create(new Version(2, 0), new Version(1, 0));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void IsCompatibleWith_WithinRange_ReturnsTrue()
    {
        StrategyCompatibility compatibility = StrategyCompatibility.Create(new Version(1, 0), new Version(2, 0));

        compatibility.IsCompatibleWith(new Version(1, 5)).Should().BeTrue();
    }

    [Fact]
    public void IsCompatibleWith_BelowMinimum_ReturnsFalse()
    {
        StrategyCompatibility compatibility = StrategyCompatibility.Create(new Version(2, 0));

        compatibility.IsCompatibleWith(new Version(1, 0)).Should().BeFalse();
    }

    [Fact]
    public void IsCompatibleWith_AboveMaximum_ReturnsFalse()
    {
        StrategyCompatibility compatibility = StrategyCompatibility.Create(new Version(1, 0), new Version(2, 0));

        compatibility.IsCompatibleWith(new Version(3, 0)).Should().BeFalse();
    }

    [Fact]
    public void IsCompatibleWith_NoMaximumDeclared_AnyVersionAboveMinimumSucceeds()
    {
        StrategyCompatibility compatibility = StrategyCompatibility.Create(new Version(1, 0));

        compatibility.IsCompatibleWith(new Version(99, 0)).Should().BeTrue();
    }

    [Fact]
    public void IsCompatibleWith_SymbolNotInSupportedList_ReturnsFalse()
    {
        StrategyCompatibility compatibility = StrategyCompatibility.Create(new Version(1, 0), supportedSymbols: [BtcUsdt]);

        compatibility.IsCompatibleWith(new Version(1, 0), EthUsdt).Should().BeFalse();
    }

    [Fact]
    public void IsCompatibleWith_SymbolInSupportedList_ReturnsTrue()
    {
        StrategyCompatibility compatibility = StrategyCompatibility.Create(new Version(1, 0), supportedSymbols: [BtcUsdt]);

        compatibility.IsCompatibleWith(new Version(1, 0), BtcUsdt).Should().BeTrue();
    }

    [Fact]
    public void IsCompatibleWith_EmptySupportedSymbols_AnySymbolAllowed()
    {
        StrategyCompatibility compatibility = StrategyCompatibility.Create(new Version(1, 0));

        compatibility.IsCompatibleWith(new Version(1, 0), EthUsdt).Should().BeTrue();
    }

    [Fact]
    public void IsCompatibleWith_WithNullPlatformVersion_Throws()
    {
        StrategyCompatibility compatibility = StrategyCompatibility.Create(new Version(1, 0));

        Action act = () => compatibility.IsCompatibleWith(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Create_WithNullMinimumVersion_Throws()
    {
        Action act = () => StrategyCompatibility.Create(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
