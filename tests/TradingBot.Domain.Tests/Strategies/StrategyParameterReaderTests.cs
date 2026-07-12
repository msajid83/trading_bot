using TradingBot.Domain.Strategies;

namespace TradingBot.Domain.Tests.Strategies;

public sealed class StrategyParameterReaderTests
{
    private static readonly List<StrategyParameterDefinition> Schema =
    [
        StrategyParameterDefinition.Create("Period", StrategyParameterType.WholeNumber, required: false, defaultValue: "14"),
        StrategyParameterDefinition.Create("Multiplier", StrategyParameterType.Number, required: false, defaultValue: "1.5"),
        StrategyParameterDefinition.Create("UseAtr", StrategyParameterType.Boolean, required: false, defaultValue: "true"),
        StrategyParameterDefinition.Create("Label", StrategyParameterType.Text, required: false, defaultValue: "default-label"),
    ];

    [Fact]
    public void GetDecimal_WithProvidedValue_ReturnsParsedValue()
    {
        Dictionary<string, string> values = new() { ["Multiplier"] = "2.5" };

        StrategyParameterReader.GetDecimal(values, Schema, "Multiplier").Should().Be(2.5m);
    }

    [Fact]
    public void GetDecimal_WithoutProvidedValue_FallsBackToDefault()
    {
        StrategyParameterReader.GetDecimal(new Dictionary<string, string>(), Schema, "Multiplier").Should().Be(1.5m);
    }

    [Fact]
    public void GetInteger_WithProvidedValue_ReturnsParsedValue()
    {
        Dictionary<string, string> values = new() { ["Period"] = "20" };

        StrategyParameterReader.GetInteger(values, Schema, "Period").Should().Be(20L);
    }

    [Fact]
    public void GetBoolean_WithoutProvidedValue_FallsBackToDefault()
    {
        StrategyParameterReader.GetBoolean(new Dictionary<string, string>(), Schema, "UseAtr").Should().BeTrue();
    }

    [Fact]
    public void GetString_WithProvidedValue_ReturnsIt()
    {
        Dictionary<string, string> values = new() { ["Label"] = "custom" };

        StrategyParameterReader.GetString(values, Schema, "Label").Should().Be("custom");
    }

    [Fact]
    public void GetDecimal_MissingWithNoDefault_Throws()
    {
        List<StrategyParameterDefinition> requiredSchema = [StrategyParameterDefinition.Create("Required", StrategyParameterType.Number)];

        Action act = () => StrategyParameterReader.GetDecimal(new Dictionary<string, string>(), requiredSchema, "Required");

        act.Should().Throw<KeyNotFoundException>();
    }
}
