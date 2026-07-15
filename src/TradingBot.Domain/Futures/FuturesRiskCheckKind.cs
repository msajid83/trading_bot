namespace TradingBot.Domain.Futures;

/// <summary>The six named checks <see cref="FuturesPreTradeRiskEngine.Evaluate"/> always runs.</summary>
public enum FuturesRiskCheckKind
{
    Permission,
    SafetyState,
    Leverage,
    LiquidationDistance,
    MaintenanceMargin,
    FundingAwareEdge,
}
