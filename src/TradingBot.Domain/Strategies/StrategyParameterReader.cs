using System.Globalization;

namespace TradingBot.Domain.Strategies;

/// <summary>Typed accessors for a strategy's parameter values, falling back to the schema's
/// declared default when a value wasn't supplied — the read-side counterpart to
/// <see cref="StrategyParameterValidator"/>. Callers should validate first; these throw if a value
/// is missing with no default, or doesn't parse (both of which
/// <see cref="StrategyParameterValidator.Validate"/> would already have flagged).</summary>
public static class StrategyParameterReader
{
    public static decimal GetDecimal(IReadOnlyDictionary<string, string> values, IReadOnlyList<StrategyParameterDefinition> schema, string name) =>
        decimal.Parse(ResolveRaw(values, schema, name), NumberStyles.Number, CultureInfo.InvariantCulture);

    public static long GetInteger(IReadOnlyDictionary<string, string> values, IReadOnlyList<StrategyParameterDefinition> schema, string name) =>
        long.Parse(ResolveRaw(values, schema, name), NumberStyles.Integer, CultureInfo.InvariantCulture);

    public static bool GetBoolean(IReadOnlyDictionary<string, string> values, IReadOnlyList<StrategyParameterDefinition> schema, string name) =>
        bool.Parse(ResolveRaw(values, schema, name));

    public static string GetString(IReadOnlyDictionary<string, string> values, IReadOnlyList<StrategyParameterDefinition> schema, string name) =>
        ResolveRaw(values, schema, name);

    private static string ResolveRaw(IReadOnlyDictionary<string, string> values, IReadOnlyList<StrategyParameterDefinition> schema, string name)
    {
        if (values.TryGetValue(name, out string? raw))
        {
            return raw;
        }

        StrategyParameterDefinition? definition = schema.FirstOrDefault(d => d.Name == name);
        if (definition?.DefaultValue is { } defaultValue)
        {
            return defaultValue;
        }

        throw new KeyNotFoundException($"Parameter '{name}' was not provided and has no declared default value.");
    }
}
