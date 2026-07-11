using System.Text.Json;
using System.Text.Json.Serialization;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Configuration;

/// <summary>
/// Deserializes an operator override layer from JSON text, treating the input as hostile per
/// docs_governance/05_Security_Standards.md: unknown fields, malformed JSON, and values that
/// don't map to valid domain value objects all reject the entire document rather than partially
/// applying it. Successfully importing a <see cref="PolicyOverride"/> does not itself apply
/// it — the caller must still pass it to <see cref="PolicyEngine.ApplyUserOverride"/>, which is
/// where ceiling clamping happens.
/// </summary>
public static class ConfigurationImporter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static PolicyOverride ImportUserOverride(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new ConfigurationImportException("Configuration document is empty.");
        }

        PolicyOverrideDto dto;

        try
        {
            dto = JsonSerializer.Deserialize<PolicyOverrideDto>(json, SerializerOptions)
                ?? throw new ConfigurationImportException("Configuration document deserialized to null.");
        }
        catch (JsonException ex)
        {
            throw new ConfigurationImportException(
                "Configuration document is malformed or contains unexpected fields.", ex);
        }

        try
        {
            return new PolicyOverride
            {
                LiveTradingEnabled = dto.LiveTradingEnabled,
                FuturesEnabled = dto.FuturesEnabled,
                RiskPerTradePercent = dto.RiskPerTradePercent is { } risk ? Percentage.Create(risk) : null,
                MaxDailyLossPercent = dto.MaxDailyLossPercent is { } loss ? Percentage.Create(loss) : null,
                MaxOpenPositions = dto.MaxOpenPositions,
                MaxOrderNotional = dto.MaxOrderNotional,
                AllowedSymbols = dto.AllowedSymbols?.Select(Symbol.Create).ToList(),
            };
        }
        catch (ArgumentException ex)
        {
            throw new ConfigurationImportException($"Configuration document contains an invalid value: {ex.Message}", ex);
        }
    }
}
