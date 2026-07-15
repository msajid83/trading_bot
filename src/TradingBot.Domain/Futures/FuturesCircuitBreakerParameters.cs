using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Futures;

/// <summary>Configurable limits for <see cref="FuturesCircuitBreakerEngine"/> — both optional,
/// mirroring <c>CircuitBreakers.CircuitBreakerParameters</c>'s "unconfigured means this specific
/// check never fires" convention.</summary>
public sealed record FuturesCircuitBreakerParameters
{
    private FuturesCircuitBreakerParameters(Percentage? maxMaintenanceMarginRatio, Percentage? maxUnrealizedLossRatio)
    {
        MaxMaintenanceMarginRatio = maxMaintenanceMarginRatio;
        MaxUnrealizedLossRatio = maxUnrealizedLossRatio;
    }

    public Percentage? MaxMaintenanceMarginRatio { get; }

    public Percentage? MaxUnrealizedLossRatio { get; }

    public static FuturesCircuitBreakerParameters Create(Percentage? maxMaintenanceMarginRatio, Percentage? maxUnrealizedLossRatio) =>
        new(maxMaintenanceMarginRatio, maxUnrealizedLossRatio);

    public static FuturesCircuitBreakerParameters Default { get; } = Create(
        maxMaintenanceMarginRatio: Percentage.FromPercent(50m),
        maxUnrealizedLossRatio: Percentage.FromPercent(20m));
}
