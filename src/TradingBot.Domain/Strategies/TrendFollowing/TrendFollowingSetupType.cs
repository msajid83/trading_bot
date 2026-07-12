namespace TradingBot.Domain.Strategies.TrendFollowing;

/// <summary>Which entry trigger produced a <see cref="TrendFollowingTradePlan"/> —
/// <see cref="TrendFollowingStrategy"/> evaluates both on every call.</summary>
public enum TrendFollowingSetupType
{
    /// <summary>Price pulled back toward the EMA within an established trend and the latest bar
    /// closed back in the trend direction — a "buy the dip" / "sell the rally" entry.</summary>
    Pullback,

    /// <summary>A confirmed break of structure in the trend direction within the last few bars —
    /// price making new progress without needing a deep pullback first.</summary>
    Continuation,
}
