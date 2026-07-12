using TradingBot.Domain.Primitives;
using TradingBot.Domain.Signals;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Regime;

/// <summary>One regime verdict: which regime, its direction (populated only for
/// <see cref="MarketRegime.Trending"/> and <see cref="MarketRegime.Breakout"/> — the only two
/// regimes with an inherent directional bias), how confident the classifier is, and a
/// human-readable explanation of which rule fired.</summary>
public sealed record MarketRegimeClassification(
    MarketRegime Regime, SignalDirection? TrendDirection, Percentage Confidence, Instant ObservedAtUtc, string Rationale);
