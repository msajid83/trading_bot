namespace TradingBot.Domain.Futures;

/// <summary>The two account-wide checks <see cref="FuturesCircuitBreakerEngine.Evaluate"/> always
/// runs — the stage 39 objective's "Futures circuit breakers."</summary>
public enum FuturesCircuitBreakerKind
{
    MaintenanceMarginRatio,
    UnrealizedLossRatio,
}
