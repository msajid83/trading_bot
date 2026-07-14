namespace TradingBot.Domain.LiveGating;

public sealed record ShadowGateResult(bool Passed, IReadOnlyList<string> Reasons);
