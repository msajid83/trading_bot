using TradingBot.Domain.Strategies;

namespace TradingBot.Domain.Tests.Strategies;

public sealed class StrategyParameterValidatorTests
{
    private static readonly List<StrategyParameterDefinition> Schema =
    [
        StrategyParameterDefinition.Create("Period", StrategyParameterType.WholeNumber, required: true, minValue: 2m, maxValue: 100m),
        StrategyParameterDefinition.Create("Multiplier", StrategyParameterType.Number, required: false, defaultValue: "1.5"),
        StrategyParameterDefinition.Create("UseAtr", StrategyParameterType.Boolean, required: false, defaultValue: "true"),
    ];

    [Fact]
    public void Validate_AllValid_ReturnsValid()
    {
        Dictionary<string, string> values = new() { ["Period"] = "14", ["Multiplier"] = "2.0", ["UseAtr"] = "false" };

        StrategyParameterValidationResult result = StrategyParameterValidator.Validate(Schema, values);

        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void Validate_MissingRequiredParameter_ReturnsError()
    {
        StrategyParameterValidationResult result = StrategyParameterValidator.Validate(Schema, new Dictionary<string, string>());

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.Contains("Period"));
    }

    [Fact]
    public void Validate_MissingOptionalParameter_IsValid()
    {
        Dictionary<string, string> values = new() { ["Period"] = "14" };

        StrategyParameterValidationResult result = StrategyParameterValidator.Validate(Schema, values);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_NonIntegerValueForWholeNumberParameter_ReturnsError()
    {
        Dictionary<string, string> values = new() { ["Period"] = "14.5" };

        StrategyParameterValidationResult result = StrategyParameterValidator.Validate(Schema, values);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.Contains("integer"));
    }

    [Fact]
    public void Validate_NonBooleanValueForBooleanParameter_ReturnsError()
    {
        Dictionary<string, string> values = new() { ["Period"] = "14", ["UseAtr"] = "maybe" };

        StrategyParameterValidationResult result = StrategyParameterValidator.Validate(Schema, values);

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validate_BelowMinimum_ReturnsError()
    {
        Dictionary<string, string> values = new() { ["Period"] = "1" };

        StrategyParameterValidationResult result = StrategyParameterValidator.Validate(Schema, values);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.Contains(">="));
    }

    [Fact]
    public void Validate_AboveMaximum_ReturnsError()
    {
        Dictionary<string, string> values = new() { ["Period"] = "101" };

        StrategyParameterValidationResult result = StrategyParameterValidator.Validate(Schema, values);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.Contains("<="));
    }

    [Fact]
    public void Validate_UnknownParameter_ReturnsError()
    {
        Dictionary<string, string> values = new() { ["Period"] = "14", ["NotDeclared"] = "1" };

        StrategyParameterValidationResult result = StrategyParameterValidator.Validate(Schema, values);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.Contains("Unknown"));
    }

    [Fact]
    public void Validate_CollectsMultipleViolationsAtOnce()
    {
        Dictionary<string, string> values = new() { ["Period"] = "1", ["UseAtr"] = "nope", ["Extra"] = "x" };

        StrategyParameterValidationResult result = StrategyParameterValidator.Validate(Schema, values);

        result.Errors.Should().HaveCount(3);
    }

    [Fact]
    public void Validate_WithNullSchema_Throws()
    {
        Action act = () => StrategyParameterValidator.Validate(null!, new Dictionary<string, string>());

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Validate_WithNullValues_Throws()
    {
        Action act = () => StrategyParameterValidator.Validate(Schema, null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
