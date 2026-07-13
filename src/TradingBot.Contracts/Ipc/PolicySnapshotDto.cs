namespace TradingBot.Contracts.Ipc;

/// <summary>The full resolved policy plus its change history, as answered over the policy IPC
/// channel — mirrors <c>Application.Configuration.EffectivePolicy</c> and
/// <c>PolicyEngine.History</c>.</summary>
public sealed record PolicySnapshotDto
{
    public required int CurrentVersion { get; init; }

    public required string OperatingMode { get; init; }

    public required EffectiveSettingDto LiveTradingEnabled { get; init; }

    public required EffectiveSettingDto FuturesEnabled { get; init; }

    /// <summary>A whole percent, e.g. <c>2</c> for 2% — matches what an operator types into the settings form.</summary>
    public required EffectiveSettingDto RiskPerTradePercent { get; init; }

    public required EffectiveSettingDto MaxDailyLossPercent { get; init; }

    public required EffectiveSettingDto MaxOpenPositions { get; init; }

    public required EffectiveSettingDto MaxOrderNotional { get; init; }

    /// <summary>Comma-joined symbol list.</summary>
    public required EffectiveSettingDto AllowedSymbols { get; init; }

    public required IReadOnlyList<PolicyChangeRecordDto> History { get; init; }
}
