namespace TradingBot.Domain.Futures;

/// <summary>How a futures position's collateral is isolated from the rest of the account.
/// <see cref="Isolated"/> is this platform's only permitted margin type — see
/// <see cref="FuturesTradingGateEvaluator"/> — because a <see cref="Cross"/> position's losses can
/// draw down the entire futures wallet balance rather than being contained to that position's own
/// margin, which conflicts with this platform's capital-preservation-first posture.</summary>
public enum MarginType
{
    Isolated,
    Cross,
}
