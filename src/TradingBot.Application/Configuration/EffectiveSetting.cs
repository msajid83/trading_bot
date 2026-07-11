namespace TradingBot.Application.Configuration;

/// <summary>One resolved field value paired with which profile layer it came from.</summary>
public sealed record EffectiveSetting<T>(T Value, EffectiveSettingSource Source);
