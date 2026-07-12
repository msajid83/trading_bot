using System.Globalization;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Strategies;

/// <summary>One entry in a strategy's declared parameter schema — part of the signed strategy
/// manifest, checked by <see cref="StrategyParameterValidator"/> against whatever values an
/// operator actually supplies before the strategy is allowed to run.
/// <see cref="MinValue"/>/<see cref="MaxValue"/> only apply to numeric types.</summary>
public sealed record StrategyParameterDefinition
{
    private StrategyParameterDefinition(
        string name, StrategyParameterType type, bool required, string? defaultValue, decimal? minValue, decimal? maxValue)
    {
        Name = name;
        Type = type;
        Required = required;
        DefaultValue = defaultValue;
        MinValue = minValue;
        MaxValue = maxValue;
    }

    public string Name { get; }

    public StrategyParameterType Type { get; }

    public bool Required { get; }

    /// <summary>Required to be non-null when <see cref="Required"/> is <see langword="false"/> —
    /// an optional parameter must have something to fall back to.</summary>
    public string? DefaultValue { get; }

    public decimal? MinValue { get; }

    public decimal? MaxValue { get; }

    public static StrategyParameterDefinition Create(
        string name, StrategyParameterType type, bool required = true, string? defaultValue = null, decimal? minValue = null, decimal? maxValue = null)
    {
        Guard.AgainstNullOrWhiteSpace(name, nameof(name));

        if (!required && defaultValue is null)
        {
            throw new ArgumentException("An optional parameter must declare a default value.", nameof(defaultValue));
        }

        if ((minValue is not null || maxValue is not null) && type is not (StrategyParameterType.Number or StrategyParameterType.WholeNumber))
        {
            throw new ArgumentException("minValue/maxValue only apply to Number or WholeNumber parameter types.", nameof(type));
        }

        if (minValue is { } min && maxValue is { } max && min > max)
        {
            throw new ArgumentException("minValue must not be greater than maxValue.", nameof(minValue));
        }

        if (defaultValue is not null)
        {
            ValidateDefaultParses(name, type, defaultValue);
        }

        return new StrategyParameterDefinition(name, type, required, defaultValue, minValue, maxValue);
    }

    private static void ValidateDefaultParses(string name, StrategyParameterType type, string defaultValue)
    {
        bool parses = type switch
        {
            StrategyParameterType.Number => decimal.TryParse(defaultValue, NumberStyles.Number, CultureInfo.InvariantCulture, out _),
            StrategyParameterType.WholeNumber => long.TryParse(defaultValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
            StrategyParameterType.Boolean => bool.TryParse(defaultValue, out _),
            StrategyParameterType.Text => true,
            _ => true,
        };

        if (!parses)
        {
            throw new ArgumentException($"Default value '{defaultValue}' for parameter '{name}' is not a valid {type}.", nameof(defaultValue));
        }
    }
}
