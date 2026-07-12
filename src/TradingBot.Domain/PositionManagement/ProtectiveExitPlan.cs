using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.PositionManagement;

/// <summary>
/// The complete, static protective structure a <see cref="ProtectiveExitTracker"/> manages for
/// one position: an initial stop, zero or more partial take-profit rungs, and optional
/// trailing/break-even/time-stop behavior layered on top. Every field beyond the take-profit list
/// is independently optional — a plan with none of them configured still has a working (if
/// inert) tracker, matching the permissive-by-default reasoning
/// <c>Risk.TradingSchedule</c>/<c>Sizing.PositionSizingParameters</c>'s exposure limits already
/// established for optional configuration elsewhere in this codebase.
/// </summary>
public sealed record ProtectiveExitPlan
{
    private ProtectiveExitPlan(
        Price? initialStopLossPrice,
        IReadOnlyList<ExitLevel> takeProfitLevels,
        TrailingStopConfig? trailing,
        BreakEvenConfig? breakEven,
        TimeStopConfig? timeStop)
    {
        InitialStopLossPrice = initialStopLossPrice;
        TakeProfitLevels = takeProfitLevels;
        Trailing = trailing;
        BreakEven = breakEven;
        TimeStop = timeStop;
    }

    /// <summary><see langword="null"/> means the position opens with no protective stop at all —
    /// see <see cref="PositionManagement.ProtectiveCoverageVerifier"/>, which exists specifically
    /// to catch this.</summary>
    public Price? InitialStopLossPrice { get; }

    /// <summary>Evaluated in list order; each level fires at most once.</summary>
    public IReadOnlyList<ExitLevel> TakeProfitLevels { get; }

    public TrailingStopConfig? Trailing { get; }

    public BreakEvenConfig? BreakEven { get; }

    public TimeStopConfig? TimeStop { get; }

    public static ProtectiveExitPlan Create(
        Price? initialStopLossPrice = null,
        IReadOnlyList<ExitLevel>? takeProfitLevels = null,
        TrailingStopConfig? trailing = null,
        BreakEvenConfig? breakEven = null,
        TimeStopConfig? timeStop = null)
    {
        // No cross-level fraction validation here: each ExitLevel.ExitFraction is relative to
        // whatever quantity remains *when that level fires*, not to the original opening size
        // (see ExitLevel's own doc comment) — a 50% level followed by a 100% level is a normal,
        // fully-consistent "take half, then take the rest" plan, not an over-100% one.
        return new ProtectiveExitPlan(initialStopLossPrice, takeProfitLevels ?? [], trailing, breakEven, timeStop);
    }
}
