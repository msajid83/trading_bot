using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.PriceAction;

/// <summary>
/// One chart-pattern candidate identified from a sequence of swing points. <see cref="ConfirmedAtUtc"/>
/// is <see langword="null"/> until price actually closes through <see cref="NecklinePrice"/> within
/// the candle series given to <see cref="ChartPatternDetector.Detect"/> — the pattern's swing shape
/// alone only makes it a candidate, not a confirmed reversal.
/// </summary>
public sealed record ChartPatternMatch(
    ChartPatternKind Kind, decimal NecklinePrice, IReadOnlyList<SwingPoint> ConstituentSwings, Instant? ConfirmedAtUtc);
