using TradingBot.Domain.Configuration;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Configuration;

/// <summary>
/// The result of resolving profile-inheritance layers into one concrete, validated
/// <see cref="TradingPolicy"/>, with every field's <see cref="EffectiveSettingSource"/> exposed
/// alongside it for UI explainability.
/// </summary>
public sealed record EffectivePolicy(
    TradingPolicy Policy,
    ConfigurationVersion Version,
    EffectiveSetting<bool> LiveTradingEnabled,
    EffectiveSetting<bool> FuturesEnabled,
    EffectiveSetting<decimal> RiskPerTradePercent,
    EffectiveSetting<decimal> MaxDailyLossPercent,
    EffectiveSetting<int> MaxOpenPositions,
    EffectiveSetting<decimal> MaxOrderNotional,
    EffectiveSetting<IReadOnlyList<Symbol>> AllowedSymbols);
