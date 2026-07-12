using TradingBot.Domain.Signals;

namespace TradingBot.Domain.Tests.Signals;

public sealed class SignalSourceDefinitionTests
{
    private static readonly SignalSourceId Rsi14 = SignalSourceId.Create("RSI-14");

    [Fact]
    public void Create_ValidValues_PopulatesFields()
    {
        SignalSourceDefinition definition = SignalSourceDefinition.Create(Rsi14, "14-period RSI", SignalCategory.Momentum, defaultWeight: 2m);

        definition.Id.Should().Be(Rsi14);
        definition.DisplayName.Should().Be("14-period RSI");
        definition.Category.Should().Be(SignalCategory.Momentum);
        definition.DefaultWeight.Should().Be(2m);
    }

    [Fact]
    public void Create_WithoutExplicitWeight_DefaultsToOne()
    {
        SignalSourceDefinition definition = SignalSourceDefinition.Create(Rsi14, "14-period RSI", SignalCategory.Momentum);

        definition.DefaultWeight.Should().Be(1m);
    }

    [Fact]
    public void Create_WithBlankDisplayName_Throws()
    {
        Action act = () => SignalSourceDefinition.Create(Rsi14, " ", SignalCategory.Momentum);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithNegativeDefaultWeight_Throws()
    {
        Action act = () => SignalSourceDefinition.Create(Rsi14, "14-period RSI", SignalCategory.Momentum, defaultWeight: -1m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
