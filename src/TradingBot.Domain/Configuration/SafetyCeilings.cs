using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Configuration;

/// <summary>
/// The absolute, hard-coded upper bounds no configuration profile or user override may exceed,
/// regardless of operating mode. These values are compiled into the binary rather than read
/// from any settings source — per the master prompt's "no hidden risk-increasing defaults" and
/// "configurable thresholds within hard ceilings" from the product vision, a ceiling that lived
/// in a config file could itself be silently loosened, which defeats the point of a ceiling.
/// Raising one of these numbers is a code change and a governance decision, not a runtime one.
/// </summary>
public sealed class SafetyCeilings
{
    private SafetyCeilings(
        Percentage maxRiskPerTradePercent,
        Percentage maxDailyLossPercent,
        int maxOpenPositions,
        decimal maxOrderNotional,
        bool futuresTradingPermitted)
    {
        MaxRiskPerTradePercent = maxRiskPerTradePercent;
        MaxDailyLossPercent = maxDailyLossPercent;
        MaxOpenPositions = maxOpenPositions;
        MaxOrderNotional = maxOrderNotional;
        FuturesTradingPermitted = futuresTradingPermitted;
    }

    /// <summary>Largest fraction of account equity any single trade may risk. 2%.</summary>
    public Percentage MaxRiskPerTradePercent { get; }

    /// <summary>Largest fraction of account equity the bot may lose in one trading day before
    /// a circuit breaker (stage 24) must halt trading. 5%.</summary>
    public Percentage MaxDailyLossPercent { get; }

    /// <summary>Largest number of concurrently open positions across all symbols.</summary>
    public int MaxOpenPositions { get; }

    /// <summary>Absolute cap, in quote-currency notional, on any single order — an
    /// account-size-independent backstop against a fat-finger or runaway sizing bug, on top of
    /// the percentage-of-equity risk limit above.</summary>
    public decimal MaxOrderNotional { get; }

    /// <summary>Always <see langword="false"/>. Futures trading is prohibited until a future
    /// stage (38/39) explicitly implements and approves it — see the master prompt's
    /// "Futures remain disabled until separately approved" rule.</summary>
    public bool FuturesTradingPermitted { get; }

    /// <summary>The one and only set of ceilings this build enforces.</summary>
    public static SafetyCeilings Default { get; } = new(
        maxRiskPerTradePercent: Percentage.FromPercent(2m),
        maxDailyLossPercent: Percentage.FromPercent(5m),
        maxOpenPositions: 10,
        maxOrderNotional: 50_000m,
        futuresTradingPermitted: false);
}
