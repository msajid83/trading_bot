using TradingBot.Domain.Signals;

namespace TradingBot.Domain.Tests.Signals;

public sealed class SignalSourceIdTests
{
    [Fact]
    public void Create_WithValidValue_TrimsAndStores()
    {
        SignalSourceId id = SignalSourceId.Create("  RSI-14  ");

        id.Value.Should().Be("RSI-14");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankValue_Throws(string? value)
    {
        Action act = () => SignalSourceId.Create(value!);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_TwiceWithSameValue_ProducesEqualInstances()
    {
        SignalSourceId first = SignalSourceId.Create("RSI-14");
        SignalSourceId second = SignalSourceId.Create("RSI-14");

        first.Should().Be(second);
    }
}
