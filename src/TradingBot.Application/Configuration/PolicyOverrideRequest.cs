namespace TradingBot.Application.Configuration;

/// <summary>
/// Raw operator input for one override submission — plain primitives, not yet validated or
/// converted into Domain value objects. <see cref="PolicySettingsService.ApplyOverride"/> is
/// where that conversion (and its failure handling) happens; keeping this record primitive-typed
/// lets a caller build one directly from unparsed UI text-box input.
/// </summary>
public sealed record PolicyOverrideRequest(
    bool? LiveTradingEnabled,
    bool? FuturesEnabled,
    decimal? RiskPerTradePercent,
    decimal? MaxDailyLossPercent,
    int? MaxOpenPositions,
    decimal? MaxOrderNotional,
    IReadOnlyList<string>? AllowedSymbols);
