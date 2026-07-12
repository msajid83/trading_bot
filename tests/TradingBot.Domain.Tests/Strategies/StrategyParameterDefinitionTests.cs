using TradingBot.Domain.Strategies;

namespace TradingBot.Domain.Tests.Strategies;

public sealed class StrategyParameterDefinitionTests
{
    [Fact]
    public void Create_ValidValues_PopulatesFields()
    {
        StrategyParameterDefinition definition = StrategyParameterDefinition.Create(
            "RsiPeriod", StrategyParameterType.WholeNumber, required: false, defaultValue: "14", minValue: 2m, maxValue: 100m);

        definition.Name.Should().Be("RsiPeriod");
        definition.Type.Should().Be(StrategyParameterType.WholeNumber);
        definition.Required.Should().BeFalse();
        definition.DefaultValue.Should().Be("14");
        definition.MinValue.Should().Be(2m);
        definition.MaxValue.Should().Be(100m);
    }

    [Fact]
    public void Create_WithBlankName_Throws()
    {
        Action act = () => StrategyParameterDefinition.Create(" ", StrategyParameterType.Text);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_OptionalWithoutDefault_Throws()
    {
        Action act = () => StrategyParameterDefinition.Create("Foo", StrategyParameterType.Text, required: false);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_MinMaxOnNonNumericType_Throws()
    {
        Action act = () => StrategyParameterDefinition.Create("Foo", StrategyParameterType.Text, minValue: 1m);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_MinGreaterThanMax_Throws()
    {
        Action act = () => StrategyParameterDefinition.Create("Foo", StrategyParameterType.Number, minValue: 10m, maxValue: 5m);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(StrategyParameterType.Number, "not-a-number")]
    [InlineData(StrategyParameterType.WholeNumber, "1.5")]
    [InlineData(StrategyParameterType.Boolean, "maybe")]
    public void Create_InvalidDefaultForType_Throws(StrategyParameterType type, string defaultValue)
    {
        Action act = () => StrategyParameterDefinition.Create("Foo", type, required: false, defaultValue: defaultValue);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(StrategyParameterType.Number, "1.5")]
    [InlineData(StrategyParameterType.WholeNumber, "14")]
    [InlineData(StrategyParameterType.Boolean, "true")]
    [InlineData(StrategyParameterType.Text, "anything")]
    public void Create_ValidDefaultForEachType_Succeeds(StrategyParameterType type, string defaultValue)
    {
        StrategyParameterDefinition definition = StrategyParameterDefinition.Create("Foo", type, required: false, defaultValue: defaultValue);

        definition.DefaultValue.Should().Be(defaultValue);
    }
}
