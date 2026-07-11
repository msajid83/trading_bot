using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Configuration;

/// <summary>
/// Code-defined, fixed <see cref="PolicyOverride"/> profiles per <see cref="OperatingMode"/> —
/// the middle layer in profile inheritance, between the conservative base default and an
/// operator's own override. None of these profiles ever sets
/// <see cref="PolicyOverride.LiveTradingEnabled"/>: entering a live-capable mode must never, by
/// itself, turn on live trading. That remains an explicit, separate opt-in the operator makes
/// through their own override — the confirmation-for-dangerous-actions requirement from
/// docs_governance/07_UI_UX_Standards.md applies to that flip regardless of mode.
/// </summary>
public static class ModeProfiles
{
    public static PolicyOverride For(OperatingMode mode, SafetyCeilings ceilings) => mode switch
    {
        // No real capital at risk in these modes: allow numeric limits up to the ceiling so
        // testing can actually exercise the full range the system permits in production.
        OperatingMode.Simulation or
        OperatingMode.Paper or
        OperatingMode.Testnet or
        OperatingMode.LiveShadow => new PolicyOverride
        {
            RiskPerTradePercent = ceilings.MaxRiskPerTradePercent,
            MaxDailyLossPercent = ceilings.MaxDailyLossPercent,
            MaxOpenPositions = ceilings.MaxOpenPositions,
            MaxOrderNotional = ceilings.MaxOrderNotional,
        },

        // Backtest/walk-forward are offline analysis passes over historical data with no
        // "current" trading policy exposure; defer entirely to the conservative base default.
        OperatingMode.Backtest or OperatingMode.WalkForward => PolicyOverride.Empty,

        // "Manual micro-size live" per docs_governance/09_Operational_Safety_Policy.md: small,
        // fixed limits well under the ceiling. Reaching the ceiling requires an explicit,
        // separately-audited operator override, not just selecting this mode.
        OperatingMode.LiveManual => new PolicyOverride
        {
            RiskPerTradePercent = Percentage.FromPercent(0.5m),
            MaxDailyLossPercent = Percentage.FromPercent(1m),
            MaxOpenPositions = 1,
            MaxOrderNotional = 100m,
        },

        // "Capped autonomous live": still materially below the ceiling by default.
        OperatingMode.LiveAutonomous => new PolicyOverride
        {
            RiskPerTradePercent = Percentage.FromPercent(1m),
            MaxDailyLossPercent = Percentage.FromPercent(2m),
            MaxOpenPositions = 3,
            MaxOrderNotional = 5_000m,
        },

        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown operating mode."),
    };
}
