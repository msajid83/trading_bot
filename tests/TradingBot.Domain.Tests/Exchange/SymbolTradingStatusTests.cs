using TradingBot.Domain.Exchange;

namespace TradingBot.Domain.Tests.Exchange;

public sealed class SymbolTradingStatusTests
{
    [Fact]
    public void Create_WithTrading_IsTradable()
    {
        SymbolTradingStatus status = SymbolTradingStatus.Create("TRADING");

        status.IsTradable.Should().BeTrue();
    }

    [Theory]
    [InlineData("BREAK")]
    [InlineData("HALT")]
    [InlineData("PRE_TRADING")]
    [InlineData("SOME_FUTURE_STATUS_NOT_YET_KNOWN")]
    public void Create_WithNonTradingStatus_IsNotTradable(string status)
    {
        SymbolTradingStatus.Create(status).IsTradable.Should().BeFalse();
    }

    [Fact]
    public void Create_NormalizesCaseAndWhitespace()
    {
        SymbolTradingStatus status = SymbolTradingStatus.Create(" trading ");

        status.Should().Be(SymbolTradingStatus.Trading);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Create_WithBlankValue_Throws(string? value)
    {
        Action act = () => SymbolTradingStatus.Create(value!);

        act.Should().Throw<ArgumentException>();
    }
}
