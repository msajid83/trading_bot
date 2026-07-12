namespace TradingBot.Domain.Strategies.BreakoutMomentum;

/// <summary>Which entry trigger produced a <see cref="BreakoutMomentumTradePlan"/> —
/// <see cref="BreakoutMomentumStrategy"/> tries them in this priority order.</summary>
public enum BreakoutMomentumSetupType
{
    /// <summary>Price pulled back to retest the broken compression boundary and resumed — the
    /// safer of the two breakout entries.</summary>
    Retest,

    /// <summary>A confirmed compression-boundary breakout still extending, with no retest yet.</summary>
    Breakout,

    /// <summary>No fresh qualifying breakout, but strong recent directional momentum (rate of
    /// change) with volume and relative-strength support.</summary>
    Momentum,
}
