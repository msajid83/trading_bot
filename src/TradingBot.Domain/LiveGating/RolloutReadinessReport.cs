using TradingBot.Domain.Validation;

namespace TradingBot.Domain.LiveGating;

/// <summary>
/// The aggregate readiness verdict this stage's objective names: every step of the mandated
/// rollout progression (walk-forward validation, paper trading, Testnet soak, and shadow mode)
/// evaluated together. Unlike each individual gate's own criteria (all optional, "permissive
/// unless configured"), every one of the four sub-gates here is mandatory — the master prompt
/// states "Backtesting, paper trading, Testnet, shadow mode and gated live rollout are mandatory,"
/// so <see cref="IsReady"/> requires all four to have both run and passed, not merely whichever
/// ones happened to be configured. Advisory only, exactly like <c>Validation.PromotionGate</c>:
/// this never itself flips <c>Configuration.OperatingMode</c> or grants live-trading authority —
/// that remains <c>Security.LiveTradingUnlockService</c>'s own separate, human-gated decision.
/// </summary>
public sealed record RolloutReadinessReport(
    PromotionGateResult WalkForwardGate, SoakResult PaperTradingGate, SoakResult TestnetSoakGate, ShadowGateResult ShadowGate)
{
    public bool IsReady => WalkForwardGate.Passed && PaperTradingGate.Passed && TestnetSoakGate.Passed && ShadowGate.Passed;

    public IReadOnlyList<string> AllReasons =>
        [.. WalkForwardGate.Reasons, .. PaperTradingGate.Reasons, .. TestnetSoakGate.Reasons, .. ShadowGate.Reasons];
}
