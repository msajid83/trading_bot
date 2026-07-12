namespace TradingBot.Domain.Signals;

/// <summary>The weighted-average verdict across every eligible signal reading, plus the full
/// per-signal breakdown (<see cref="Contributions"/>) that produced it.</summary>
public sealed record CompositeScore(decimal Value, SignalDirection Direction, IReadOnlyList<SignalContribution> Contributions);
