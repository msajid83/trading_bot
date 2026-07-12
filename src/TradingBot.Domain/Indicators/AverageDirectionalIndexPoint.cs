using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>One ADX (Average Directional Index) reading: trend strength (<see cref="Adx"/>,
/// unsigned — it measures strength, not direction) alongside the directional indicators
/// (<see cref="PlusDi"/>/<see cref="MinusDi"/>) whose relative size indicates which direction is
/// dominant.</summary>
public sealed record AverageDirectionalIndexPoint(Instant Timestamp, decimal Adx, decimal PlusDi, decimal MinusDi);
