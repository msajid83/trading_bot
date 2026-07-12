using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.PriceAction;

/// <summary>A confirmed local extreme (fractal) in a candle series — the foundational unit every
/// other detector in this namespace (support/resistance, structure breaks, channels, chart
/// patterns, divergence) builds on.</summary>
public sealed record SwingPoint(Instant Timestamp, decimal Price, SwingPointType Type);
