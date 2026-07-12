namespace TradingBot.Domain.CircuitBreakers;

/// <summary>
/// The eight named circuit-breaker categories stage 24's objective lists. Every category runs on
/// every <see cref="CircuitBreakerEngine.Evaluate"/> call, mirroring
/// <c>Risk.PreTradeRiskEngine</c>'s "always run every check" discipline.
/// </summary>
public enum CircuitBreakerKind
{
    /// <summary>A single trade's realized loss, as a fraction of equity, exceeds a limit.</summary>
    PerTradeLoss,

    /// <summary>Cumulative realized loss for the current UTC calendar day exceeds a limit.</summary>
    DailyLoss,

    /// <summary>Cumulative realized loss over the trailing 7 days exceeds a limit.</summary>
    WeeklyLoss,

    /// <summary>Cumulative realized loss over a configurable rolling window exceeds a limit.</summary>
    RollingLoss,

    /// <summary>Peak-to-trough equity decline exceeds a limit.</summary>
    Drawdown,

    /// <summary>The trailing run of consecutive losing trades exceeds a limit.</summary>
    ConsecutiveLoss,

    /// <summary>Cumulative realized loss attributable to one strategy exceeds a limit — scoped,
    /// not system-wide.</summary>
    StrategyLoss,

    /// <summary>Cumulative realized loss attributable to one symbol exceeds a limit — scoped, not
    /// system-wide.</summary>
    SymbolLoss,
}
