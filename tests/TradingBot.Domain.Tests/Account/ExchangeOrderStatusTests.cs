using TradingBot.Domain.Account;

namespace TradingBot.Domain.Tests.Account;

public sealed class ExchangeOrderStatusTests
{
    [Theory]
    [InlineData("FILLED")]
    [InlineData("CANCELED")]
    [InlineData("REJECTED")]
    [InlineData("EXPIRED")]
    [InlineData("EXPIRED_IN_MATCH")]
    public void IsTerminal_ForKnownTerminalStatuses_IsTrue(string status)
    {
        ExchangeOrderStatus.Create(status).IsTerminal.Should().BeTrue();
    }

    [Theory]
    [InlineData("NEW")]
    [InlineData("PARTIALLY_FILLED")]
    [InlineData("PENDING_CANCEL")]
    [InlineData("SOME_FUTURE_STATUS")]
    public void IsTerminal_ForNonTerminalOrUnrecognizedStatuses_IsFalse(string status)
    {
        ExchangeOrderStatus.Create(status).IsTerminal.Should().BeFalse();
    }

    [Fact]
    public void Create_NormalizesCaseAndWhitespace()
    {
        ExchangeOrderStatus.Create(" new ").Should().Be(ExchangeOrderStatus.New);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Create_WithBlankValue_Throws(string? value)
    {
        Action act = () => ExchangeOrderStatus.Create(value!);

        act.Should().Throw<ArgumentException>();
    }
}
