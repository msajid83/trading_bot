namespace TradingBot.Domain.PositionManagement;

/// <summary>Which single protective mechanism produced an <see cref="ExitDecision"/> —
/// "single-owner" in the sense that exactly one of these, never a combination, is ever the
/// reason for a given decision; see <see cref="ProtectiveExitTracker.Evaluate"/>'s priority
/// order.</summary>
public enum ExitActionKind
{
    /// <summary>No exit condition is met.</summary>
    None,

    /// <summary>The original, never-moved protective stop was breached.</summary>
    StopLoss,

    /// <summary>A trailing-adjusted stop was breached.</summary>
    TrailingStop,

    /// <summary>A break-even-adjusted stop was breached.</summary>
    BreakEven,

    /// <summary>A partial or final take-profit level was reached.</summary>
    TakeProfit,

    /// <summary>The position's maximum configured holding duration elapsed.</summary>
    TimeStop,
}
