using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Diagnostics;

/// <summary>One implausible jump between two consecutive <see cref="ClockJumpDetector.Observe"/>
/// readings — the system clock moved backward at all, or forward by more than
/// <see cref="ClockJumpDetector"/>'s configured tolerance. <see cref="Delta"/> is
/// <c>ObservedAtUtc - PreviousObservedAtUtc</c>, negative for a backward jump.</summary>
public sealed record ClockJumpFinding(
    ClockJumpDirection Direction, Instant PreviousObservedAtUtc, Instant ObservedAtUtc, TimeSpan Delta);
