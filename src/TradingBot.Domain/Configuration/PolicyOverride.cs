using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Configuration;

/// <summary>
/// A partial layer in the profile-inheritance chain: every field is nullable, meaning "no
/// opinion, defer to the layer beneath". The Application-layer policy engine merges an ordered
/// list of these (base defaults, then a mode-specific profile, then a user override) into one
/// concrete <see cref="TradingPolicy"/>, clamping to <see cref="SafetyCeilings"/> as needed.
/// A layer can only ever tighten or match the layer beneath in effect — the engine clamps, it
/// never lets a later layer silently loosen a limit past the ceiling.
/// </summary>
public sealed record PolicyOverride
{
    public static PolicyOverride Empty { get; } = new();

    public bool? LiveTradingEnabled { get; init; }

    public bool? FuturesEnabled { get; init; }

    public Percentage? RiskPerTradePercent { get; init; }

    public Percentage? MaxDailyLossPercent { get; init; }

    public int? MaxOpenPositions { get; init; }

    public decimal? MaxOrderNotional { get; init; }

    public IReadOnlyList<Symbol>? AllowedSymbols { get; init; }
}
