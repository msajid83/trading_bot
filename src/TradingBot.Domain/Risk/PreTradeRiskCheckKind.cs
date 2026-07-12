namespace TradingBot.Domain.Risk;

/// <summary>
/// The twelve named pre-trade check categories <see cref="PreTradeRiskEngine"/> evaluates, per
/// stage 22's objective. Every category runs on every evaluation — there is no partial pipeline —
/// so an operator reviewing a <see cref="RiskDecision"/> can always see the complete picture, not
/// just the first failure.
/// </summary>
public enum PreTradeRiskCheckKind
{
    /// <summary>The system itself (bot process, safety posture) is in a state that permits new
    /// trades.</summary>
    Readiness,

    /// <summary>The intent and the market data it was based on are recent enough to trust.</summary>
    Freshness,

    /// <summary>The order's price and quantity satisfy the exchange's own filters for this
    /// symbol.</summary>
    Filters,

    /// <summary>The account holds sufficient free balance to cover the order.</summary>
    Balance,

    /// <summary>The order's notional value is within exchange and policy limits.</summary>
    Notional,

    /// <summary>The current bid/ask spread is tight enough to trade.</summary>
    Spread,

    /// <summary>Estimated market-order slippage for the requested size is within tolerance.</summary>
    Slippage,

    /// <summary>The intent's reward-to-risk ratio clears the configured minimum.</summary>
    RewardToRisk,

    /// <summary>The intent's reward, net of estimated round-trip cost, is positive.</summary>
    ExpectedNetEdge,

    /// <summary>No open position or pending intent already exists for this symbol/side.</summary>
    Duplicate,

    /// <summary>The current time falls within the configured trading schedule.</summary>
    Schedule,

    /// <summary>Market volatility/regime is not too extreme to trade safely.</summary>
    Volatility,
}
