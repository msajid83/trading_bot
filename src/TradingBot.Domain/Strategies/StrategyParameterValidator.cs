using System.Globalization;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Strategies;

/// <summary>
/// Validates operator-supplied parameter values against a strategy's declared schema, collecting
/// every violation rather than stopping at the first — the same "report the whole picture, not
/// just one error at a time" approach <c>Configuration.TradingPolicy.Validate</c> established in
/// stage 03. Checks: every required parameter is present, every provided value parses as its
/// declared type and satisfies its declared min/max bounds, and no unrecognized parameter name was
/// supplied (an unknown key most often means a typo or a stale value left over from a previous
/// version of the strategy — flagging it beats silently ignoring it).
/// </summary>
public static class StrategyParameterValidator
{
    public static StrategyParameterValidationResult Validate(
        IReadOnlyList<StrategyParameterDefinition> schema, IReadOnlyDictionary<string, string> providedValues)
    {
        Guard.AgainstNull(schema, nameof(schema));
        Guard.AgainstNull(providedValues, nameof(providedValues));

        List<string> errors = [];
        HashSet<string> knownNames = [.. schema.Select(s => s.Name)];

        foreach (StrategyParameterDefinition definition in schema)
        {
            if (!providedValues.TryGetValue(definition.Name, out string? raw))
            {
                if (definition.Required)
                {
                    errors.Add($"Missing required parameter '{definition.Name}'.");
                }
                continue;
            }

            ValidateValue(definition, raw, errors);
        }

        foreach (string key in providedValues.Keys)
        {
            if (!knownNames.Contains(key))
            {
                errors.Add($"Unknown parameter '{key}' is not declared by this strategy.");
            }
        }

        return new StrategyParameterValidationResult(errors.Count == 0, errors);
    }

    private static void ValidateValue(StrategyParameterDefinition definition, string raw, List<string> errors)
    {
        switch (definition.Type)
        {
            case StrategyParameterType.Number:
                if (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal decimalValue))
                {
                    errors.Add($"Parameter '{definition.Name}' must be a decimal number.");
                }
                else
                {
                    ValidateRange(definition, decimalValue, errors);
                }
                break;

            case StrategyParameterType.WholeNumber:
                if (!long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long integerValue))
                {
                    errors.Add($"Parameter '{definition.Name}' must be an integer.");
                }
                else
                {
                    ValidateRange(definition, integerValue, errors);
                }
                break;

            case StrategyParameterType.Boolean:
                if (!bool.TryParse(raw, out _))
                {
                    errors.Add($"Parameter '{definition.Name}' must be 'true' or 'false'.");
                }
                break;

            case StrategyParameterType.Text:
                break;
        }
    }

    private static void ValidateRange(StrategyParameterDefinition definition, decimal value, List<string> errors)
    {
        if (definition.MinValue is { } min && value < min)
        {
            errors.Add($"Parameter '{definition.Name}' must be >= {min}.");
        }

        if (definition.MaxValue is { } max && value > max)
        {
            errors.Add($"Parameter '{definition.Name}' must be <= {max}.");
        }
    }
}
