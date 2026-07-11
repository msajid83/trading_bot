using System.Text.Json;
using TradingBot.Domain.Configuration;

namespace TradingBot.Application.Configuration;

/// <summary>Serializes the operator's override layer to secret-free JSON text. No file I/O
/// happens here — writing the result to disk is a later stage's (Infrastructure/Desktop)
/// concern; this type only guarantees what goes into the string.</summary>
public static class ConfigurationExporter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
    };

    public static string ExportUserOverride(PolicyOverride userOverride)
    {
        SecretFreeGuard.AssertSecretFree<PolicyOverrideDto>();

        var dto = new PolicyOverrideDto
        {
            LiveTradingEnabled = userOverride.LiveTradingEnabled,
            FuturesEnabled = userOverride.FuturesEnabled,
            RiskPerTradePercent = userOverride.RiskPerTradePercent?.Value,
            MaxDailyLossPercent = userOverride.MaxDailyLossPercent?.Value,
            MaxOpenPositions = userOverride.MaxOpenPositions,
            MaxOrderNotional = userOverride.MaxOrderNotional,
            AllowedSymbols = userOverride.AllowedSymbols?.Select(s => s.Value).ToList(),
        };

        return JsonSerializer.Serialize(dto, SerializerOptions);
    }
}
