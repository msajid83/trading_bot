namespace TradingBot.Application.Configuration;

/// <summary>
/// The wire format for import/export of the operator's override layer (see
/// <see cref="PolicyEngine"/>). Deliberately plain, primitive-typed fields — no domain value
/// objects, no secrets. <see cref="ConfigurationImporter"/> deserializes this with unknown
/// members disallowed, so a JSON document containing any field this type doesn't declare
/// (e.g. an accidentally-pasted API key) is rejected outright rather than silently ignored.
/// </summary>
public sealed class PolicyOverrideDto
{
    public bool? LiveTradingEnabled { get; set; }

    public bool? FuturesEnabled { get; set; }

    /// <summary>Fraction in [0, 1], matching <c>Percentage.Value</c> directly (e.g. 0.02 = 2%).</summary>
    public decimal? RiskPerTradePercent { get; set; }

    /// <summary>Fraction in [0, 1].</summary>
    public decimal? MaxDailyLossPercent { get; set; }

    public int? MaxOpenPositions { get; set; }

    public decimal? MaxOrderNotional { get; set; }

    public List<string>? AllowedSymbols { get; set; }
}
