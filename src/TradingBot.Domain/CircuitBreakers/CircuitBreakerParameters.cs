using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.CircuitBreakers;

/// <summary>
/// Configurable thresholds for every <see cref="CircuitBreakerKind"/> except
/// <see cref="CircuitBreakerKind.DailyLoss"/>, which always reuses
/// <c>Configuration.TradingPolicy.MaxDailyLossPercent</c> instead of a duplicated setting —
/// <c>Configuration.SafetyCeilings.MaxDailyLossPercent</c>'s own stage-3 doc comment already
/// named this exact stage as the consumer ("before a circuit breaker (stage 24) must halt
/// trading"). Every other limit is independently optional (<see langword="null"/> means "not
/// enforced"), the same reasoning <c>Sizing.PositionSizingParameters</c>'s exposure limits and
/// <c>Risk.TradingSchedule</c> already established for optional safety configuration.
/// </summary>
public sealed record CircuitBreakerParameters
{
    private CircuitBreakerParameters(
        Percentage? maxPerTradeLossPercent,
        Percentage? maxWeeklyLossPercent,
        TimeSpan rollingWindow,
        Percentage? maxRollingLossPercent,
        Percentage? maxDrawdownPercent,
        int? maxConsecutiveLosses,
        Percentage? maxStrategyLossPercent,
        Percentage? maxSymbolLossPercent,
        TimeSpan rollingLossCooldown,
        TimeSpan consecutiveLossCooldown)
    {
        MaxPerTradeLossPercent = maxPerTradeLossPercent;
        MaxWeeklyLossPercent = maxWeeklyLossPercent;
        RollingWindow = rollingWindow;
        MaxRollingLossPercent = maxRollingLossPercent;
        MaxDrawdownPercent = maxDrawdownPercent;
        MaxConsecutiveLosses = maxConsecutiveLosses;
        MaxStrategyLossPercent = maxStrategyLossPercent;
        MaxSymbolLossPercent = maxSymbolLossPercent;
        RollingLossCooldown = rollingLossCooldown;
        ConsecutiveLossCooldown = consecutiveLossCooldown;
    }

    public Percentage? MaxPerTradeLossPercent { get; }

    /// <summary>Fraction of equity, evaluated over the trailing 7 days from the evaluation time.</summary>
    public Percentage? MaxWeeklyLossPercent { get; }

    /// <summary>The sliding window <see cref="MaxRollingLossPercent"/> is measured over.</summary>
    public TimeSpan RollingWindow { get; }

    public Percentage? MaxRollingLossPercent { get; }

    /// <summary>Fraction of peak equity; a breach reuses <c>Safety.SafetyTrigger.SevereDrawdown</c>.</summary>
    public Percentage? MaxDrawdownPercent { get; }

    public int? MaxConsecutiveLosses { get; }

    public Percentage? MaxStrategyLossPercent { get; }

    public Percentage? MaxSymbolLossPercent { get; }

    /// <summary>How long a <see cref="CircuitBreakerKind.RollingLoss"/> breach's
    /// <see cref="ActiveCooldown"/> lasts.</summary>
    public TimeSpan RollingLossCooldown { get; }

    /// <summary>How long a <see cref="CircuitBreakerKind.ConsecutiveLoss"/> breach's
    /// <see cref="ActiveCooldown"/> lasts.</summary>
    public TimeSpan ConsecutiveLossCooldown { get; }

    public static CircuitBreakerParameters Create(
        Percentage? maxPerTradeLossPercent = null,
        Percentage? maxWeeklyLossPercent = null,
        TimeSpan? rollingWindow = null,
        Percentage? maxRollingLossPercent = null,
        Percentage? maxDrawdownPercent = null,
        int? maxConsecutiveLosses = null,
        Percentage? maxStrategyLossPercent = null,
        Percentage? maxSymbolLossPercent = null,
        TimeSpan? rollingLossCooldown = null,
        TimeSpan? consecutiveLossCooldown = null)
    {
        if (maxConsecutiveLosses is < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxConsecutiveLosses), maxConsecutiveLosses, "Value must be at least 1.");
        }

        TimeSpan resolvedRollingWindow = rollingWindow ?? TimeSpan.FromHours(4);
        TimeSpan resolvedRollingLossCooldown = rollingLossCooldown ?? TimeSpan.FromHours(1);
        TimeSpan resolvedConsecutiveLossCooldown = consecutiveLossCooldown ?? TimeSpan.FromMinutes(30);

        if (resolvedRollingWindow <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(rollingWindow), rollingWindow, "Value must be strictly positive.");
        }

        if (resolvedRollingLossCooldown <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(rollingLossCooldown), rollingLossCooldown, "Value must be strictly positive.");
        }

        if (resolvedConsecutiveLossCooldown <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(consecutiveLossCooldown), consecutiveLossCooldown, "Value must be strictly positive.");
        }

        return new CircuitBreakerParameters(
            maxPerTradeLossPercent,
            maxWeeklyLossPercent,
            resolvedRollingWindow,
            maxRollingLossPercent,
            maxDrawdownPercent,
            maxConsecutiveLosses,
            maxStrategyLossPercent,
            maxSymbolLossPercent,
            resolvedRollingLossCooldown,
            resolvedConsecutiveLossCooldown);
    }
}
