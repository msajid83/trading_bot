using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Risk;

/// <summary>
/// A set of recurring UTC blackout windows during which new trades must not be initiated.
/// <see cref="Unrestricted"/> (no windows) is the permissive default — unlike every other
/// pre-trade check, an unconfigured schedule is not itself evidence of unsafe conditions, so it
/// does not fail closed the way a missing account snapshot or missing regime classification does.
/// </summary>
public sealed record TradingSchedule
{
    private TradingSchedule(IReadOnlyList<TradingBlackoutWindow> blackoutWindows)
    {
        BlackoutWindows = blackoutWindows;
    }

    public IReadOnlyList<TradingBlackoutWindow> BlackoutWindows { get; }

    public static TradingSchedule Unrestricted { get; } = new([]);

    public static TradingSchedule Create(IReadOnlyList<TradingBlackoutWindow> blackoutWindows)
    {
        Guard.AgainstNull(blackoutWindows, nameof(blackoutWindows));
        return new TradingSchedule([.. blackoutWindows]);
    }

    public bool IsWithinSchedule(Instant nowUtc) => !BlackoutWindows.Any(window => window.Contains(nowUtc));
}
